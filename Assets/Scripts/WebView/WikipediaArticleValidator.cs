// ======================================================
// WikipediaArticleValidator.cs
// 作成者   : 高橋一翔
// 作成日時 : 2026-11-30
// 更新日時 : 2026-12-01
// ======================================================

using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// Wikipediaの記事URLと記事情報を検証する
/// </summary>
public static class WikipediaArticleValidator
{
    private const string WIKIPEDIA_BASE_URL =
        "https://ja.wikipedia.org/wiki/";

    private const string WIKIPEDIA_API_URL =
        "https://ja.wikipedia.org/w/api.php";

    private const int ARTICLE_NAMESPACE_ID = 0;

    // 標準名前空間以外の名前空間名・別名
    private static readonly HashSet<string> EXCLUDED_NAMESPACES =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "特別",
            "Special",
            "ノート",
            "Talk",
            "利用者",
            "User",
            "利用者‐トーク",
            "User talk",
            "Wikipedia",
            "Wikipedia‐ノート",
            "Wikipedia talk",
            "ファイル",
            "File",
            "画像",
            "Image",
            "Media",
            "MediaWiki",
            "MediaWiki‐ノート",
            "MediaWiki talk",
            "テンプレート",
            "Template",
            "テンプレート‐ノート",
            "Template talk",
            "ヘルプ",
            "Help",
            "ヘルプ‐ノート",
            "Help talk",
            "カテゴリ",
            "Category",
            "カテゴリ‐ノート",
            "Category talk",
            "ポータル",
            "Portal",
            "プロジェクト",
            "Project",
            "モジュール",
            "Module",
            "ガジェット",
            "Gadget",
            "ガジェット定義",
            "Gadget definition"
        };

    /// <summary>
    /// 通常遷移用の記事URLを検証する
    /// API通信は行わず、URLの形式と名前空間を検証する
    /// </summary>
    /// <param name="url">検証する記事URL</param>
    /// <param name="articleData">検証した記事情報</param>
    /// <returns>記事URLとして許可できる場合はtrue</returns>
    public static bool TryValidateArticleUrl(
        string url,
        out GoalArticleData articleData)
    {
        articleData = default;

        // URLと記事タイトルを取得する
        if (!TryGetArticleTitle(url, out string articleTitle))
        {
            return false;
        }

        // 標準名前空間以外を除外する
        if (HasExcludedNamespace(articleTitle))
        {
            return false;
        }

        // 記事情報を作成する
        string articleUrl = CreateArticleUrl(articleTitle);

        articleData = new GoalArticleData(
            articleTitle,
            articleUrl);

        return true;
    }

    /// <summary>
    /// ゴール記事をAPIで検証し、正式な記事情報を取得する
    /// </summary>
    /// <param name="url">検証する記事URL</param>
    /// <returns>正式な記事情報。取得できない場合はnull</returns>
    public static async UniTask<GoalArticleData?> ResolveCanonicalArticleAsync(
        string url)
    {
        // 通常遷移と同じURL検証を行う
        if (!TryValidateArticleUrl(url, out GoalArticleData articleData))
        {
            return null;
        }

        // APIリクエストURLを作成する
        string requestUrl =
            $"{WIKIPEDIA_API_URL}" +
            $"?action=query" +
            $"&titles={UnityWebRequest.EscapeURL(articleData.Title)}" +
            $"&redirects=1" +
            $"&format=json" +
            $"&formatversion=2";

        using UnityWebRequest request =
            UnityWebRequest.Get(requestUrl);

        try
        {
            // APIリクエストを実行する
            await request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning(
                    $"Wikipedia記事の検証に失敗しました: {request.error}");

                return null;
            }

            // APIレスポンスを解析する
            ApiResponse response =
                JsonUtility.FromJson<ApiResponse>(
                    request.downloadHandler.text);

            if (response?.query?.pages == null ||
                response.query.pages.Length == 0)
            {
                return null;
            }

            PageData page = response.query.pages[0];

            // 通常記事かどうかを検証する
            if (page.pageid <= 0 ||
                page.missing ||
                page.ns != ARTICLE_NAMESPACE_ID ||
                string.IsNullOrWhiteSpace(page.title))
            {
                return null;
            }

            // 正式な記事タイトルとURLを作成する
            string canonicalTitle = page.title;
            string canonicalUrl = CreateArticleUrl(canonicalTitle);

            return new GoalArticleData(
                canonicalTitle,
                canonicalUrl);
        }
        catch (Exception exception)
        {
            Debug.LogWarning(
                $"Wikipedia記事の検証中にエラーが発生しました: {exception.Message}");

            return null;
        }
    }

    /// <summary>
    /// URLから記事タイトルを取得する
    /// </summary>
    /// <param name="url">検証するURL</param>
    /// <param name="articleTitle">取得した記事タイトル</param>
    /// <returns>URLが許可された形式の場合はtrue</returns>
    private static bool TryGetArticleTitle(
        string url,
        out string articleTitle)
    {
        articleTitle = null;

        // URLの基本形式を検証する
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri uri) ||
            uri.Scheme != Uri.UriSchemeHttps ||
            !string.Equals(
                uri.Host,
                "ja.wikipedia.org",
                StringComparison.OrdinalIgnoreCase) ||
            !uri.IsDefaultPort ||
            !string.IsNullOrEmpty(uri.UserInfo) ||
            !uri.AbsolutePath.StartsWith(
                "/wiki/",
                StringComparison.Ordinal))
        {
            return false;
        }

        // URLのクエリを検証する
        if (HasInvalidQuery(uri.Query))
        {
            return false;
        }

        // 記事タイトルを取得する
        try
        {
            articleTitle = Uri.UnescapeDataString(
                uri.AbsolutePath.Substring("/wiki/".Length)
            ).Replace('_', ' ').Trim();
        }
        catch (UriFormatException)
        {
            return false;
        }

        return !string.IsNullOrWhiteSpace(articleTitle);
    }

    /// <summary>
    /// 除外対象のクエリが含まれているか判定する
    /// </summary>
    /// <param name="query">URLのクエリ</param>
    /// <returns>除外対象が含まれている場合はtrue</returns>
    private static bool HasInvalidQuery(string query)
    {
        if (string.IsNullOrEmpty(query))
        {
            return false;
        }

        string[] parameters = query.TrimStart('?').Split('&');

        foreach (string parameter in parameters)
        {
            string[] values = parameter.Split(new[] { '=' }, 2);

            string key;
            string value;

            try
            {
                key = Uri.UnescapeDataString(values[0].Replace('+', ' '));
                value = values.Length > 1
                    ? Uri.UnescapeDataString(values[1].Replace('+', ' '))
                    : string.Empty;
            }
            catch (UriFormatException)
            {
                return true;
            }

            // 未作成記事へのリンクを除外
            if (key.Equals(
                    "redlink",
                    StringComparison.OrdinalIgnoreCase) &&
                value == "1")
            {
                return true;
            }

            // 編集・履歴・差分などの操作を除外
            if (key.Equals("action", StringComparison.OrdinalIgnoreCase) &&
                !value.Equals("view", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (key.Equals("diff", StringComparison.OrdinalIgnoreCase) ||
                key.Equals("oldid", StringComparison.OrdinalIgnoreCase) ||
                key.Equals("curid", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 標準名前空間以外のタイトルか判定する
    /// </summary>
    /// <param name="articleTitle">記事タイトル</param>
    /// <returns>除外対象の名前空間の場合はtrue</returns>
    private static bool HasExcludedNamespace(string articleTitle)
    {
        int colonIndex = articleTitle.IndexOf(':');

        if (colonIndex <= 0)
        {
            return false;
        }

        string namespaceName = articleTitle
            .Substring(0, colonIndex)
            .Trim();

        return EXCLUDED_NAMESPACES.Contains(namespaceName);
    }

    /// <summary>
    /// 記事タイトルからWikipediaの記事URLを作成する
    /// </summary>
    /// <param name="articleTitle">記事タイトル</param>
    /// <returns>記事URL</returns>
    private static string CreateArticleUrl(string articleTitle)
    {
        return WIKIPEDIA_BASE_URL +
            Uri.EscapeDataString(articleTitle.Replace(' ', '_'));
    }

    /// <summary>
    /// Wikipedia APIレスポンス
    /// </summary>
    [Serializable]
    private class ApiResponse
    {
        public QueryData query;
    }

    /// <summary>
    /// 記事情報
    /// </summary>
    [Serializable]
    private class QueryData
    {
        public PageData[] pages;
    }

    /// <summary>
    /// ページ情報
    /// </summary>
    [Serializable]
    private class PageData
    {
        public int pageid;
        public int ns;
        public bool missing;
        public string title;
    }
}