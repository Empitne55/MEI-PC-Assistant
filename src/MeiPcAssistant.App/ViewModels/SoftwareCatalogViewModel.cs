using System.Collections.ObjectModel;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Enums;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.App.ViewModels;

public sealed class SoftwareCatalogViewModel : ViewModelBase
{
    private readonly ISoftwareCatalogService _catalog;
    private readonly ISoftwareInstallService _install;
    private readonly IExternalLinkService _links;
    private readonly List<SoftwareItemViewModel> _all = new();

    private SoftwareCatalogSnapshot? _snapshot;
    private SoftwareCategoryFilter? _selectedCategory;
    private string _searchText = "";
    private string _catalogStatus = "";
    private string _wingetStatus = "";
    private string _installStatus = "";
    private string _itemsStatus = "";
    private bool _isLoading;
    private bool _isRefreshing;
    private bool _isInstalling;
    private bool _lastRefreshSucceeded;

    private bool? _wingetAvailable;
    private string _wingetVersion = "";
    private string _wingetError = "";
    private string _installStatusKey = "";
    private object?[] _installStatusArgs = Array.Empty<object?>();

    public ObservableCollection<SoftwareItemViewModel> Items { get; } = new();
    public ObservableCollection<SoftwareCategoryFilter> Categories { get; } = new();

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value ?? ""))
                ApplyFilter();
        }
    }

    public SoftwareCategoryFilter? SelectedCategory
    {
        get => _selectedCategory;
        set
        {
            if (SetProperty(ref _selectedCategory, value))
                ApplyFilter();
        }
    }

    public string CatalogStatus
    {
        get => _catalogStatus;
        private set => SetProperty(ref _catalogStatus, value);
    }

    public string WingetStatus
    {
        get => _wingetStatus;
        private set => SetProperty(ref _wingetStatus, value);
    }

    public string InstallStatus
    {
        get => _installStatus;
        private set => SetProperty(ref _installStatus, value);
    }

    public string ItemsStatus
    {
        get => _itemsStatus;
        private set => SetProperty(ref _itemsStatus, value);
    }

    public bool IsLoading
    {
        get => _isLoading;
        private set => SetProperty(ref _isLoading, value);
    }

    public bool IsRefreshing
    {
        get => _isRefreshing;
        private set => SetProperty(ref _isRefreshing, value);
    }

    public bool IsInstalling
    {
        get => _isInstalling;
        private set => SetProperty(ref _isInstalling, value);
    }

    public AsyncRelayCommand RefreshCommand { get; }
    public RelayCommand<SoftwareItemViewModel> OpenOfficialCommand { get; }
    public RelayCommand<SoftwareItemViewModel> OpenRepositoryCommand { get; }
    public RelayCommand<SoftwareItemViewModel> OpenDownloadCommand { get; }

    public SoftwareCatalogViewModel(
        ISoftwareCatalogService catalog,
        ISoftwareInstallService install,
        IExternalLinkService links)
    {
        _catalog = catalog;
        _install = install;
        _links = links;

        var L = LocalizationManager.Instance;
        _catalogStatus = L.Get("Software_CatalogLoading");
        _wingetStatus = L.Get("Software_WingetChecking");
        _itemsStatus = L.Format("Software_ItemsCountFormat", 0, 0);

        BuildCategoryOptions(null);
        RefreshCommand = new AsyncRelayCommand(RefreshAsync, () => !IsRefreshing && !IsLoading);
        OpenOfficialCommand = new RelayCommand<SoftwareItemViewModel>(OpenOfficial);
        OpenRepositoryCommand = new RelayCommand<SoftwareItemViewModel>(item => OpenUrl(item?.RepositoryUrl));
        OpenDownloadCommand = new RelayCommand<SoftwareItemViewModel>(item => OpenUrl(item?.DownloadUrl));

        _ = LoadAsync();
    }

    public async Task LoadAsync()
    {
        if (IsLoading) return;
        IsLoading = true;
        CatalogStatus = LocalizationManager.Instance.Get("Software_CatalogLoading");
        RefreshCommand.RaiseCanExecuteChanged();
        try
        {
            _snapshot = await _catalog.LoadAsync();
            _lastRefreshSucceeded = false;
            RebuildItems();
            UpdateCatalogStatus();
        }
        catch (Exception ex)
        {
            CatalogStatus = LocalizationManager.Instance.Format("Software_CatalogLoadFailed", ex.Message);
        }
        finally
        {
            IsLoading = false;
            RefreshCommand.RaiseCanExecuteChanged();
        }

        await CheckWingetAsync();
    }

    public async Task RefreshAsync()
    {
        if (IsRefreshing || IsLoading) return;
        IsRefreshing = true;
        CatalogStatus = LocalizationManager.Instance.Get("Software_CatalogRefreshing");
        RefreshCommand.RaiseCanExecuteChanged();
        try
        {
            var result = await _catalog.RefreshAsync();
            if (result.Snapshot is not null)
            {
                _snapshot = result.Snapshot;
                RebuildItems();
            }
            _lastRefreshSucceeded = result.Succeeded;
            if (result.Succeeded)
            {
                UpdateCatalogStatus();
            }
            else
            {
                CatalogStatus = LocalizationManager.Instance.Format(
                    "Software_CatalogRefreshFailed",
                    string.IsNullOrWhiteSpace(result.Error)
                        ? LocalizationManager.Instance.Get("Software_UnknownError")
                        : result.Error);
            }
        }
        catch (Exception ex)
        {
            _lastRefreshSucceeded = false;
            CatalogStatus = LocalizationManager.Instance.Format("Software_CatalogRefreshFailed", ex.Message);
        }
        finally
        {
            IsRefreshing = false;
            RefreshCommand.RaiseCanExecuteChanged();
        }
    }

    public async Task InstallAsync(SoftwareItemViewModel? item)
    {
        if (item is null || IsInstalling) return;
        if (item.Item.InstallMethod != SoftwareInstallMethod.Winget)
        {
            OpenOfficial(item);
            return;
        }

        IsInstalling = true;
        SetInstallStatus("Software_Installing", item.Name);
        try
        {
            var result = await _install.InstallAsync(item.Item);
            if (result.Succeeded && result.Verified)
                SetInstallStatus("Software_InstallSuccess", item.Name);
            else if (result.Succeeded)
                SetInstallStatus("Software_InstallUnverified", item.Name);
            else
                SetInstallStatus("Software_InstallFailed", item.Name,
                    string.IsNullOrWhiteSpace(result.Error)
                        ? LocalizationManager.Instance.Get("Software_UnknownError")
                        : result.Error);
        }
        catch (Exception ex)
        {
            SetInstallStatus("Software_InstallFailed", item.Name, ex.Message);
        }
        finally
        {
            IsInstalling = false;
        }
    }

    private async Task CheckWingetAsync()
    {
        try
        {
            var availability = await _install.CheckWingetAsync();
            _wingetAvailable = availability.Available;
            _wingetVersion = availability.Version;
            _wingetError = availability.Error;
        }
        catch (Exception ex)
        {
            _wingetAvailable = false;
            _wingetError = ex.Message;
        }
        UpdateWingetStatus();
    }

    private void OpenOfficial(SoftwareItemViewModel? item)
    {
        OpenUrl(item?.OfficialUrl);
    }

    private void OpenUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return;
        if (!_links.Open(url))
            SetInstallStatus("Software_LinkFailed", url);
    }

    private void BuildCategoryOptions(SoftwareCategory? keep)
    {
        Categories.Clear();
        Categories.Add(new SoftwareCategoryFilter(null));
        foreach (var category in Enum.GetValues<SoftwareCategory>())
            Categories.Add(new SoftwareCategoryFilter(category));

        var selected = Categories.FirstOrDefault(c => c.Category == keep) ?? Categories[0];
        _selectedCategory = selected;
        OnPropertyChanged(nameof(SelectedCategory));
    }

    private void RebuildItems()
    {
        _all.Clear();
        if (_snapshot is not null)
        {
            foreach (var item in _snapshot.Items)
                _all.Add(new SoftwareItemViewModel(item));
        }
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        Items.Clear();
        var query = _searchText.Trim();
        var category = _selectedCategory?.Category;
        foreach (var item in _all)
        {
            if (category is not null && item.Item.Category != category) continue;
            if (query.Length > 0 && !Matches(item, query)) continue;
            Items.Add(item);
        }
        ItemsStatus = LocalizationManager.Instance.Format(
            "Software_ItemsCountFormat", Items.Count, _all.Count);
    }

    private static bool Matches(SoftwareItemViewModel item, string query)
        => item.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
           item.Description.Contains(query, StringComparison.OrdinalIgnoreCase) ||
           item.Developer.Contains(query, StringComparison.OrdinalIgnoreCase) ||
           item.PackageId.Contains(query, StringComparison.OrdinalIgnoreCase);

    private void UpdateCatalogStatus()
    {
        var L = LocalizationManager.Instance;
        if (_snapshot is null)
        {
            CatalogStatus = L.Get("Software_CatalogUnavailable");
            return;
        }

        if (_lastRefreshSucceeded)
        {
            CatalogStatus = L.Format("Software_CatalogRefreshed", _snapshot.Version);
            return;
        }

        CatalogStatus = _snapshot.IsBuiltIn
            ? L.Format("Software_CatalogBuiltIn", _snapshot.Version)
            : L.Format("Software_CatalogCached", _snapshot.Version);
    }

    private void UpdateWingetStatus()
    {
        var L = LocalizationManager.Instance;
        if (_wingetAvailable is true)
            WingetStatus = L.Format("Software_WingetAvailable", _wingetVersion);
        else if (_wingetAvailable is false)
            WingetStatus = L.Format(
                "Software_WingetUnavailable",
                string.IsNullOrWhiteSpace(_wingetError) ? L.Get("Software_UnknownError") : _wingetError);
    }

    private void SetInstallStatus(string key, params object?[] args)
    {
        _installStatusKey = key;
        _installStatusArgs = args;
        UpdateInstallStatus();
    }

    private void UpdateInstallStatus()
    {
        if (string.IsNullOrEmpty(_installStatusKey))
        {
            InstallStatus = "";
            return;
        }
        InstallStatus = LocalizationManager.Instance.Format(_installStatusKey, _installStatusArgs);
    }

    protected override void OnLanguageChanged()
    {
        var keep = _selectedCategory?.Category;
        BuildCategoryOptions(keep);
        RebuildItems();
        UpdateCatalogStatus();
        UpdateWingetStatus();
        UpdateInstallStatus();
    }
}
