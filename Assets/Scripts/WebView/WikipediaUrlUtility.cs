// ======================================================
// WikipediaUrlUtility.cs
// 作成者   : 高橋一翔
// 作成日時 : 2026-11-27
// 更新日時 : 2026-11-27
// ======================================================

using System;

/// <summary>
/// WikipediaのURLに関する処理を提供する
/// </summary>
public static class WikipediaUrlUtility
{
    /// <summary>
    /// 禁止する記事タイトル
    /// </summary>
    private static readonly string[] BLOCKED_ARTICLE_TITLES =
    {
        // 検索
        "Special:Search",
        "特別:検索",

        // アカウント作成
        "Special:CreateAccount",
        "特別:アカウント作成",

        // ログイン
        "Special:UserLogin",
        "特別:ログイン",

        // ログアウト
        "Special:UserLogout",
        "特別:ログアウト"
    };

    /// <summary>
    /// 日本語版Wikipediaの記事URLから記事タイトルを取得する
    /// </summary>
    /// <param name="url">判定するURL</param>
    /// <param name="articleTitle">取得した記事タイトル</param>
    /// <returns>有効な記事URLの場合はtrue</returns>
    public static bool TryGetArticleTitle(
        string url,
        out string articleTitle)
    {
        articleTitle = null;

        if (!Uri.TryCreate(
            url,
            UriKind.Absolute,
            out Uri uri))
        {
            return false;
        }

        // 日本語版WikipediaのHTTPS通信に限定
        if (uri.Scheme != Uri.UriSchemeHttps ||
            !string.Equals(
                uri.Host,
                "ja.wikipedia.org",
                StringComparison.OrdinalIgnoreCase) ||
            !uri.IsDefaultPort ||
            !string.IsNullOrEmpty(uri.UserInfo))
        {
            return false;
        }

        const string ARTICLE_PATH = "/wiki/";

        if (!uri.AbsolutePath.StartsWith(
            ARTICLE_PATH,
            StringComparison.Ordinal))
        {
            return false;
        }

        try
        {
            // URLから記事名を取得
            articleTitle = Uri.UnescapeDataString(
                uri.AbsolutePath.Substring(ARTICLE_PATH.Length));
        }
        catch (UriFormatException)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(articleTitle))
        {
            return false;
        }

        // 禁止対象のページへの遷移を拒否
        foreach (string blockedTitle in BLOCKED_ARTICLE_TITLES)
        {
            if (string.Equals(
                articleTitle,
                blockedTitle,
                StringComparison.OrdinalIgnoreCase) ||
                articleTitle.StartsWith(
                    blockedTitle + "/",
                    StringComparison.OrdinalIgnoreCase))
            {
                articleTitle = null;
                return false;
            }
        }

        return true;
    }
}