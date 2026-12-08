// ======================================================
// GameEndedMessage.cs
// 作成者   : 高橋一翔
// 作成日時 : 2026-11-30
// 更新日時 : 2026-11-30
// ======================================================

/// <summary>
/// ゲーム終了を通知するメッセージ
/// </summary>
public struct GameEndedMessage
{
    /// <summary>
    /// ゲームクリア状態
    /// </summary>
    public bool IsClear { get; }

    /// <summary>
    /// コンストラクタ
    /// </summary>
    /// <param name="isClear">ゲームクリア状態</param>
    public GameEndedMessage(bool isClear)
    {
        IsClear = isClear;
    }
}