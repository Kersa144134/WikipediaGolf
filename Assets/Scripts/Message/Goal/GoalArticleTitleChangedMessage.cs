// ======================================================
// GoalArticleTitleChangedMessage.cs
// 作成者   : 高橋一翔
// 作成日時 : 2026-11-30
// 更新日時 : 2026-11-30
// ======================================================

/// <summary>
/// ゴール記事のタイトル変更を通知するメッセージ
/// </summary>
public class GoalArticleTitleChangedMessage
{
    /// <summary>
    /// ゴール記事のタイトル
    /// </summary>
    public string Title { get; }

    /// <summary>
    /// コンストラクタ
    /// </summary>
    /// <param name="title">ゴール記事のタイトル</param>
    public GoalArticleTitleChangedMessage(string title)
    {
        Title = title;
    }
}