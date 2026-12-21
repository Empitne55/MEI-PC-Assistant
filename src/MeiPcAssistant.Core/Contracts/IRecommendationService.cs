namespace MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Models;

public interface IRecommendationService
{
    List<Finding> Analyze(ScanResult result);
}
