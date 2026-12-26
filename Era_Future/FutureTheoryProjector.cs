using HarmonicVector.Core;

namespace HarmonicVector.EraFuture;

/// <summary>
/// 把已封存的音符投影成樂理座標。之後做 3D 軌道時，只要把回傳的 X/Y/Z
/// 交給畫面層的 Godot.Vector3，不必再改樂理模型。
/// </summary>
public sealed class FutureTheoryProjector : IEraFutureModule
{
    public string ModuleId => "era-future.theory-space";
    public string DisplayName => "三維樂理空間投影";

    public IReadOnlyList<TheoryVector3> ProjectToTheorySpace(Score preservedWorks)
        => MusicTheoryCore.MapScore(preservedWorks, EraDepth.Future);
}
