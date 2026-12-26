using HarmonicVector.Core;

namespace HarmonicVector.EraPresent;

/// <summary>
/// 現在時代的掛載點。目前沒有具體玩法。
/// 未來要加入玩法時，實作這個介面並在啟動時註冊；請透過 <see cref="Score"/> 讀寫，不要直接改畫面節點。
/// </summary>
public interface IEraPresentModule
{
    string ModuleId { get; }
    string DisplayName { get; }
    void Attach(Score score);
    void Detach();
}
