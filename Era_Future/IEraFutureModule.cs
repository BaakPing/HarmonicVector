using HarmonicVector.Core;

namespace HarmonicVector.EraFuture;

/// <summary>
/// 未來時代的掛載點。負責把過去與現在留存的樂譜投影到三維樂理座標。
/// 現階段只提供資料，不建立 3D 節點。
/// </summary>
public interface IEraFutureModule
{
    string ModuleId { get; }
    string DisplayName { get; }
    IReadOnlyList<TheoryVector3> ProjectToTheorySpace(Score preservedWorks);
}
