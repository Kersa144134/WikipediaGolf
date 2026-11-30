// ======================================================
// WikipediaNavigationCount.cs
// 作成者   : 高橋一翔
// 作成日時 : 2026-11-27
// 更新日時 : 2026-11-27
// ======================================================

/// <summary>
/// Wikipediaのページ遷移回数を管理する
/// </summary>
public class WikipediaNavigationCount
{
    /// <summary>
    /// ページ遷移回数
    /// </summary>
    public int NavigationCount { get; private set; }

    /// <summary>
    /// ページ遷移回数を加算する
    /// </summary>
    public void Increment()
    {
        NavigationCount++;
    }
}