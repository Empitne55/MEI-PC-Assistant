namespace MeiGamingOptimizer.Core.Contracts;
using MeiGamingOptimizer.Core.Models;

public interface IRecommendationService
{
    List<Finding> Analyze(ScanResult result);
}
