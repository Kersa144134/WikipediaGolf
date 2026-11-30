// ======================================================
// GoalArticleData.cs
// 作成者   : 高橋一翔
// 作成日時 : 2026-11-30
// 更新日時 : 2026-11-30
// ======================================================

/// <summary>
/// ゴール記事の情報を保持する
/// </summary>
public struct GoalArticleData
{
    /// <summary>
    /// 記事タイトル
    /// </summary>
    public string Title { get; }

    /// <summary>
    /// 記事URL
    /// </summary>
    public string Url { get; }

    /// <summary>
    /// コンストラクタ
    /// </summary>
    /// <param name="title">記事タイトル</param>
    /// <param name="url">記事URL</param>
    public GoalArticleData(string title, string url)
    {
        Title = title;
        Url = url;
    }
}