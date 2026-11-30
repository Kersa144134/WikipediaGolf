// ======================================================
// WikipediaArticleValidator.cs
// 作成者   : 高橋一翔
// 作成日時 : 2026-11-30
// 更新日時 : 2026-11-30
// ======================================================

using System;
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

    /// <summary>
    /// 記事URLを検証し、転送先の正式な記事情報を取得する
    /// </summary>
    /// <param name="url">検証する記事URL</param>
    /// <returns>正式な記事情報。取得できない場合はnull</returns>
    public static async UniTask<GoalArticleData?> ResolveCanonicalArticleAsync(
        string url)
    {
        // URLの形式を検証する
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri uri) ||
            uri.Scheme != Uri.UriSchemeHttps ||
            uri.Host != "ja.wikipedia.org" ||
            !uri.IsDefaultPort ||
            !string.IsNullOrEmpty(uri.UserInfo) ||
            !uri.AbsolutePath.StartsWith("/wiki/", StringComparison.Ordinal))
        {
            return null;
        }

        // 記事タイトルを取得する
        string articleTitle;

        try
        {
            articleTitle = Uri.UnescapeDataString(
                uri.AbsolutePath.Substring("/wiki/".Length));
        }
        catch (UriFormatException)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(articleTitle))
        {
            return null;
        }

        // APIリクエストURLを作成する
        string requestUrl =
            $"{WIKIPEDIA_API_URL}" +
            $"?action=query" +
            $"&titles={UnityWebRequest.EscapeURL(articleTitle)}" +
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
                JsonUtility.FromJson<ApiResponse>(request.downloadHandler.text);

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
            string canonicalUrl =
                WIKIPEDIA_BASE_URL +
                Uri.EscapeDataString(canonicalTitle.Replace(' ', '_'));

            // 正式な記事情報を返す
            return new GoalArticleData(canonicalTitle, canonicalUrl);
        }
        catch (Exception exception)
        {
            Debug.LogWarning(
                $"Wikipedia記事の検証中にエラーが発生しました: {exception.Message}");

            return null;
        }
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