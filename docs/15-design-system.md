# Дизайн-система MEI PC Assistant (этап 11)

Документ описывает визуальную систему, токены, компоненты и проверенные ограничения
интерфейса после этапа 11. Дизайн следует фирменному стилю иконок: тёмный AMOLED-фон,
глубокие фиолетовые акценты, светлая тема с той же семантикой и единая структура страниц.

## 1. Архитектура ресурсов

Все визуальные ресурсы находятся в `src/MeiPcAssistant.App/Resources/` и подключаются
в `App.xaml` в порядке:

1. `Colors.xaml` — примитивные цвета (`Dark*` и `Light*`).
2. `Theme.Dark.xaml` — стартовая семантическая тема; словарь можно заменить на `Theme.Light.xaml`.
3. Стили: `Typography.xaml`, `Spacing.xaml`, `Cards.xaml`, `Buttons.xaml`, `Inputs.xaml`,
   `Navigation.xaml`, `Tables.xaml`, `Charts.xaml`, `Dialogs.xaml`, `Monitoring.xaml`.

`ThemeManager.Apply("dark" | "light")` заменяет словарь темы в `Application.Current.Resources`
и вызывает `ThemeChanged`. Все стили и страницы обращаются к кистям через
`DynamicResource`, поэтому переключение темы не требует перезапуска. Выбор сохраняется
в `settings.json` (`AppSettings.Theme`), применяется при старте в `App.xaml.cs`.
Переключатели находятся в «Настройки → Оформление» и в верхней панели (кнопка-луна/солнце).

## 2. Семантические токены

Используются 28 кистей (ключи одинаковы в обеих темах):

| Токен | Назначение |
|---|---|
| `AppBackground` | фон рабочей области и окон |
| `SidebarBackground`, `TopBarBackground` | боковая панель и верхняя панель |
| `SurfaceBackground`, `SurfaceSecondary`, `SurfaceNested` | карточки, вложенные карточки, таблицы и пилюли |
| `SurfaceHover`, `SurfaceSelected` | наведение и выбранный элемент |
| `BorderPrimary`, `BorderSecondary`, `BorderActive` | разделители и рамки |
| `TextPrimary`, `TextSecondary`, `TextMuted` | основной, вторичный и служебный текст |
| `AccentPrimary`, `AccentSecondary`, `AccentHover`, `AccentSoft`, `AccentGlow` | фирменный фиолетовый акцент |
| `StatusSuccess`, `StatusWarning`, `StatusError`, `StatusInfo` | состояния |
| `ChartBackground`, `ChartGrid`, `ChartPrimary`, `ChartSecondary` | графики |
| `OnAccent` | текст на акцентной заливке |

### Тёмная тема

| Токен | HEX |
|---|---|
| AppBackground | `#09090D` |
| SidebarBackground | `#0C0B12` |
| TopBarBackground | `#0E0D15` |
| SurfaceBackground / SurfaceSecondary / SurfaceNested | `#15141E` / `#101018` / `#1B1926` |
| SurfaceHover / SurfaceSelected | `#242033` / `#241536` |
| BorderPrimary / BorderSecondary / BorderActive | `#292638` / `#201E2D` / `#6040A0` |
| TextPrimary / TextSecondary / TextMuted | `#F3F0FA` / `#AAA5B8` / `#777184` |
| AccentPrimary / AccentSecondary / AccentHover | `#7845D6` / `#5425A8` / `#8F5CE8` |
| StatusSuccess / Warning / Error / Info | `#3DDC84` / `#FFB74D` / `#FF5C6C` / `#64B5F6` |
| ChartBackground / ChartGrid / ChartPrimary / ChartSecondary | `#111019` / `#262232` / `#9B6BFF` / `#64B5F6` |

### Светлая тема

| Токен | HEX |
|---|---|
| AppBackground | `#F4F2F8` |
| SidebarBackground / TopBarBackground / SurfaceBackground | `#FFFFFF` |
| SurfaceSecondary / SurfaceNested | `#EFECF5` / `#F7F5FA` |
| SurfaceHover / SurfaceSelected | `#F0EAFB` / `#EDE3FC` |
| BorderPrimary / BorderSecondary / BorderActive | `#E3DEEB` / `#EFECF5` / `#C9B5ED` |
| TextPrimary / TextSecondary / TextMuted | `#201B2A` / `#625B70` / `#898296` |
| AccentPrimary / AccentSecondary / AccentHover | `#7040C4` / `#5425A8` / `#5C32AE` |
| StatusSuccess / Warning / Error / Info | `#178A4C` / `#A65D00` / `#C62828` / `#175FBF` |
| ChartBackground / ChartGrid / ChartPrimary / ChartSecondary | `#FAF9FD` / `#E6E1EF` / `#7040C4` / `#175FBF` |

Примитивные цвета не используются страницами напрямую — только через семантические кисти.
Для светлой темы системная строка заголовка окна перекрашивается через `DwmSetWindowAttribute`
в `MainWindow.xaml.cs`; при смене темы атрибут обновляется.

## 3. Типографика

- Основной шрифт: `Segoe UI Variable Text`, резерв — `Segoe UI`.
- Иконки: `Segoe Fluent Icons`, резерв — `Segoe MDL2 Assets` (`IconFont`).
- Базовый размер 13 px, базовый цвет `TextPrimary`.
- `H1` 27 px SemiBold — заголовок страницы (`PageHeader`); `H2` 17 px; `H3` 14 px.
- `PageSubtitle` 13 px, `Secondary` 12 px, `Caption` 11 px.
- `MetricLarge` 28 px и `Metric` 21 px (в компактных карточках дашборда допускается 19–20 px),
  `MetricLabel` 11 px.
- Длинные подписи и подсказки переносятся (`TextWrapping=Wrap` у базового `TextBlock`),
  `Secondary` наследуется от базового стиля, поэтому перенос не теряется.

## 4. Отступы и компоненты

Из `Spacing.xaml`: `PageMargin=28,20,28,24`, `CardMargin=0,0,0,14`,
`CardPadding=18` (`Small=14`, `Large=22`), `MetricPadding=16`;
радиусы: карточки 14, контролы 10, малые элементы 8, пилюли 20.

- **Карточки:** `Card`, `AccentCard`, `MetricCard`, `InnerCard`, `Pill`, `DialogCard`.
  Карточки имеют фон `SurfaceBackground`, рамку `BorderPrimary` и мягкую тень.
- **Заголовок страницы:** `Controls/PageHeader.xaml` (`Title`, `Subtitle`, иконка).
  Используется на всех 11 страницах; кнопки действий размещаются рядом через общий Grid.
- **Кнопки:** `PrimaryButton` (и он же неявный стиль `Button`), `SecondaryButton`,
  `GhostButton`, `DangerButton`, `IconButton`, `SmallButton`, `LinkButton`.
- **Поля:** неявные тёмные/светлые стили `TextBox`, `CheckBox` (свой шаблон),
  `ComboBox`, `ComboBoxItem`, `Slider`, `ScrollViewer`.
- **Навигация:** `ListBox`/`ListBoxItem` с фиолетовым индикатором; `CategoryListBox`
  и `CategoryListItem` — для внутренних категорий мониторинга.
- **Таблицы:** `TableRow`, `TableHeaderRow`; **графики:** `ChartFrame`, `ChartTitle`,
  `ChartCaption`, `ChartLegend`; **диалоги:** `DialogWindow`, `DialogBackdrop`, `DialogBody`.
- **Мониторинг:** `Monitoring.xaml` содержит `MonitorMetricTile`, `MonitorChartCard`,
  `MonitorStatusPill`, `MonitorEmptyText`, `MonitorSensorRowTemplate`.
- **Иконка приложения:** `Assets/app.ico` в заголовке окна, exe, ярлыках и установщике;
  иконка трея загружается из ресурса `Assets/tray.ico` с безопасным fallback.
  В сайдбаре используется отдельный чёткий `Assets/brand-logo.png` (512×512,
  масштабирование с LANCZOS/UnsharpMask), а не маленький ICO.

## 5. Оболочка и навигация

- Строка заголовка окна системная; её цвет синхронизируется с выбранной темой через
  `DwmSetWindowAttribute` (`MainWindow.xaml.cs`) и обновляется при переключении темы.
- Верхняя панель (56 px): иконка и название текущего раздела (хлебная крошка),
  индикатор «Локальный режим» и кнопка переключения темы.
- Боковая панель (258 px): фирменный логотип 58×58, слоган, список из 11 разделов,
  компактная нижняя плашка версии (одна строка).
- 11 разделов: Главная, Диагностика ПК, Драйверы, Каталог программ, Оптимизация Windows,
  Мониторинг, Автозагрузка, История изменений, Сообщество, Поддержать, Настройки.
  Прежняя вкладка «Автосканирование» перенесена в «Настройки → Фоновый мониторинг и трей».
- Все страницы используют единый `PageHeader` и `Card`-секции; длинные списки находятся
  в `ScrollViewer`.

## 6. Дашборд (Главная)

- Приветствие по времени суток, подзаголовок и `PageHeader`.
- Hero-карточка полного сканирования: кнопка запуска, время последнего сканирования,
  статус готовности (зелёная/жёлтая пилюля) и рекомендуемый профиль питания.
- Четыре карточки состояния системы: процессор (ядра/потоки), видеокарта и версия драйвера,
  ОЗУ (модули и частота), накопители (количество и суммарный объём). Значения берутся
  из реального `HardwareInfo`, при отсутствии скана показываются прочерки и подсказка.
- Блоки «Последние действия» (из SQLite `AppliedChanges`, последние три) и
  «Рекомендации» (из фактических находок диагностики; при нуле — «Рекомендаций нет»).
- Быстрые действия: переходы к Диагностике, Мониторингу, Драйверам, Оптимизации,
  Истории и Настройкам. Дашборд обновляется автоматически после сканирования.

## 7. Мониторинг

- 7 внутренних категорий: Обзор, Процессор, Видеокарта, Память, Накопители, Сеть,
  Доп. датчики. Названия, единицы и подсказки локализованы через RESX.
- 60-секундные графики (обновление 1 раз в секунду) на `Controls/LineChart.xaml`:
  загрузка CPU/GPU, температура/частота, ОЗУ, VRAM, диски, скорость сети.
  Нулевые и отсутствующие значения не подменяются: линия строится только по реальным
  точкам, а карточки показывают датчик только при наличии `Value`.
- Значения форматируются с текущей культурой; для отсутствующего значения в таблице
  выводится `—`. Классификация оборудования, фильтрация виртуальных сетевых адаптеров
  и выбор единиц (KB/s при < 1 MiB/s, MB/s начиная с 1 MiB/s) вынесены в
  `Core/Monitoring/MonitoringRules.cs` и покрыты unit-тестами.
- Недоступные в среде датчики (например, накопители в песочнице) не придумываются:
  категория показывает «Накопители не найдены».

## 8. Анимации и адаптивность

- Отдельных сюжетных анимаций нет: используются нативные переходы состояний WPF
  (наведение, фокус, нажатие), мгновенное переключение темы и мгновенная смена страниц.
  Это осознанное ограничение: ресурсы не тратятся на фоновые таймеры, интерфейс остаётся
  отзывчивым. Тема меняет цвета через `DynamicResource` без перерисовки дерева.
- Окно: минимальный размер 1000×640, стартовый 1220×800. Сетки используют `*`-колонки,
  карточки сжимаются; на страницах есть вертикальный `ScrollViewer`. На узких размерах
  подписи и значения сокращаются (`TextTrimming`), а заголовок и кнопки не перекрываются.
- Горизонтальной прокрутки страницы нет; при уменьшении ширины контент остаётся читаемым.
- Границы: Windows 10 не проверялась физически; при отсутствии датчиков LHM часть
  категорий мониторинга пуста; аппаратные единицы и точность зависят от драйверов.

## 9. Проверки и скриншоты

- Debug/Release сборки без предупреждений и ошибок; `tools/TestRunner` — 118 passed /
  0 failed / 0 skipped (включая тесты `MonitoringRulesTests` и `DriverMatcherTests`).
- UI Automation: 11 разделов, 3 ComboBox, переключение RU/EN и dark/light,
  сохранение темы и языка после перезапуска; реальный скан ПК; Home/History после скана;
  запуск/остановка мониторинга.
- Скриншоты (вне git, в `artifacts/`):
  - `qa-v5-dark-home.png`, `qa-v5-light-home.png` — дашборд до скана;
  - `qa-v5-dark-diagnostics.png`, `qa-v5-dark-catalog.png`,
    `qa-v5-dark-optimization.png`, `qa-v5-dark-history.png`, `qa-v5-dark-support.png`;
  - `qa-v5-light-diagnostics.png`, `qa-v5-light-drivers.png`, `qa-v5-light-monitoring.png`,
    `qa-v5-light-autostart.png`, `qa-v5-light-community.png`, `qa-v5-light-support.png`;
  - `qa-v5-dark-settings.png`, `qa-v5-light-settings.png`, `qa-v5-light-settings-en.png`;
  - `qa-v6-home-after-scan.png`, `qa-v6-diagnostics-after-scan.png`,
    `qa-v6-history-after-scan.png`, `qa-v6-monitoring-running.png`;
  - `qa-v4-monitor-overview.png`, `qa-v4-monitor-cpu.png`, `qa-v4-monitor-gpu.png`,
    `qa-v4-monitor-ram.png`, `qa-v4-monitor-storage.png`, `qa-v4-monitor-network.png`,
    `qa-v4-monitor-sensors.png`.
  - `qa-v7-main.png`, `qa-v7-drivers.png` — обновлённые логотип/плашка версии и раздел
    «Драйверы» с текстами установки (на текущем ПК отсутствующих драйверов нет).
- Временные QA-скрипты и тестовые каталоги в git не входят.
