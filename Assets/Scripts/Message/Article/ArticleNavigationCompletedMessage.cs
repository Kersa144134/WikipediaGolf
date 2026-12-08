// ======================================================
// ArticleNavigationCompletedMessage.cs
// 作成者   : 高橋一翔
// 作成日時 : 2026-11-30
// 更新日時 : 2026-11-30
// ======================================================

/// <summary>
/// Wikipediaの記事遷移完了を通知するメッセージ
/// </summary>
public struct ArticleNavigationCompletedMessage
{
    /// <summary>
    /// 遷移先URL
    /// </summary>
    public string Url { get; }

    /// <summary>
    /// コンストラクタ
    /// </summary>
    /// <param name="url">遷移先URL</param>
    public ArticleNavigationCompletedMessage(string url)
    {
        Url = url;
    }
}