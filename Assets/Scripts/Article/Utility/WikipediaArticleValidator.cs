// ======================================================
// WikipediaArticleValidator.cs
// 作成者   : 高橋一翔
// 作成日時 : 2026-11-30
// 更新日時 : 2026-12-08
// ======================================================

using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// Wikipediaの記事URLと記事情報を検証する
/// </summary>
public static class WikipediaArticleValidator
{
    /// <summary>
    /// Wikipediaの記事URL
    /// </summary>
    private const string WIKIPEDIA_BASE_URL =
        "https://ja.wikipedia.org/wiki/";

    /// <summary>
    /// Wikipedia APIのURL
    /// </summary>
    private const string WIKIPEDIA_API_URL =
        "https://ja.wikipedia.org/w/api.php";

    /// <summary>
    /// Wikipediaのホスト名
    /// </summary>
    private const string WIKIPEDIA_HOST =
        "ja.wikipedia.org";

    /// <summary>
    /// Wikipediaの記事パス
    /// </summary>
    private const string ARTICLE_PATH =
        "/wiki/";

    /// <summary>
    /// 通常記事の名前空間ID
    /// </summary>
    private const int ARTICLE_NAMESPACE_ID = 0;

    /// <summary>
    /// Wikipedia APIのアクション
    /// </summary>
    private const string API_ACTION =
        "query";

    /// <summary>
    /// Wikipedia APIのレスポンス形式
    /// </summary>
    private const string API_FORMAT =
        "json";

    /// <summary>
    /// Wikipedia APIのレスポンス形式バージョン
    /// </summary>
    private const int API_FORMAT_VERSION = 2;

    /// <summary>
    /// Wikipedia APIに送る利用者情報
    /// </summary>
    private const string API_USER_AGENT =
        "WikipediaGolf/1.0 (Unity)";

    /// <summary>
    /// 標準名前空間以外の名前空間名・別名
    /// </summary>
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

        if (!TryGetArticleTitle(url, out string articleTitle) ||
            HasExcludedNamespace(articleTitle))
        {
            return false;
        }

        // 検証済みの記事情報を作成
        articleData = new GoalArticleData(
            articleTitle,
            CreateArticleUrl(articleTitle));

        return true;
    }

    /// <summary>
    /// ゴール記事をAPIで検証し、正式な記事情報を取得する
    /// </summary>
    /// <param name="url">検証する記事URL</param>
    /// <param name="cancellationToken">キャンセルトークン</param>
    /// <returns>正式な記事情報。取得できない場合はnull</returns>
    public static async UniTask<GoalArticleData?> ResolveCanonicalArticleAsync(
        string url,
        CancellationToken cancellationToken)
    {
        // URLの基本検証
        if (!TryValidateArticleUrl(url, out GoalArticleData articleData))
        {
            return null;
        }

        // APIリクエストURLを作成
        string requestUrl = CreateApiRequestUrl(articleData.Title);

        using UnityWebRequest request = UnityWebRequest.Get(requestUrl);

        // API利用者情報を設定
        request.SetRequestHeader(
            "Api-User-Agent",
            API_USER_AGENT);

        try
        {
            // APIリクエストを実行
            await request.SendWebRequest()
                .ToUniTask(cancellationToken: cancellationToken);

            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning(
                    $"Wikipedia記事の検証に失敗しました: {request.error}");

                return null;
            }

            // APIレスポンスを解析
            ApiResponse response =
                JsonUtility.FromJson<ApiResponse>(
                    request.downloadHandler.text);

            if (!TryGetCanonicalArticle(response, out GoalArticleData canonicalArticle))
            {
                return null;
            }

            return canonicalArticle;
        }
        catch (OperationCanceledException)
        {
            // キャンセルは呼び出し元に伝える
            throw;
        }
        catch (Exception exception)
        {
            Debug.LogWarning(
                $"Wikipedia記事の検証中にエラーが発生しました: {exception.Message}");

            return null;
        }
    }

    /// <summary>
    /// Wikipedia APIのリクエストURLを作成する
    /// </summary>
    /// <param name="articleTitle">記事タイトル</param>
    /// <returns>APIリクエストURL</returns>
    private static string CreateApiRequestUrl(string articleTitle)
    {
        return $"{WIKIPEDIA_API_URL}" +
               $"?action={API_ACTION}" +
               $"&titles={UnityWebRequest.EscapeURL(articleTitle)}" +
               "&redirects=1" +
               $"&format={API_FORMAT}" +
               $"&formatversion={API_FORMAT_VERSION}";
    }

    /// <summary>
    /// APIレスポンスから正式な記事情報を取得する
    /// </summary>
    /// <param name="response">APIレスポンス</param>
    /// <param name="articleData">正式な記事情報</param>
    /// <returns>有効な記事情報を取得できた場合はtrue</returns>
    private static bool TryGetCanonicalArticle(
        ApiResponse response,
        out GoalArticleData articleData)
    {
        articleData = default;

        if (response?.query?.pages == null ||
            response.query.pages.Length == 0)
        {
            return false;
        }

        PageData page = response.query.pages[0];

        // 記事の存在と名前空間を検証
        if (page.pageid <= 0 ||
            page.missing ||
            page.ns != ARTICLE_NAMESPACE_ID ||
            string.IsNullOrWhiteSpace(page.title))
        {
            return false;
        }

        // 正式な記事情報を作成
        articleData = new GoalArticleData(
            page.title,
            CreateArticleUrl(page.title));

        return true;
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

        // URLの基本形式を検証
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri uri) ||
            uri.Scheme != Uri.UriSchemeHttps ||
            !string.Equals(
                uri.Host,
                WIKIPEDIA_HOST,
                StringComparison.OrdinalIgnoreCase) ||
            !uri.IsDefaultPort ||
            !string.IsNullOrEmpty(uri.UserInfo) ||
            !uri.AbsolutePath.StartsWith(
                ARTICLE_PATH,
                StringComparison.Ordinal))
        {
            return false;
        }

        // URLのクエリを検証
        if (HasInvalidQuery(uri.Query))
        {
            return false;
        }

        try
        {
            // URLエンコードを解除して記事タイトルを取得
            articleTitle = Uri.UnescapeDataString(
                uri.AbsolutePath.Substring(ARTICLE_PATH.Length))
                .Replace('_', ' ')
                .Trim();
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

        // クエリパラメーターを順番に検証
        int startIndex = 1;

        while (startIndex <= query.Length)
        {
            int endIndex = query.IndexOf('&', startIndex);

            if (endIndex < 0)
            {
                endIndex = query.Length;
            }

            string parameter = query.Substring(
                startIndex,
                endIndex - startIndex);

            if (IsInvalidParameter(parameter))
            {
                return true;
            }

            startIndex = endIndex + 1;
        }

        return false;
    }

    /// <summary>
    /// 除外対象のクエリパラメーターか判定する
    /// </summary>
    /// <param name="parameter">クエリパラメーター</param>
    /// <returns>除外対象の場合はtrue</returns>
    private static bool IsInvalidParameter(string parameter)
    {
        int separatorIndex = parameter.IndexOf('=');

        string key;
        string value;

        try
        {
            key = Uri.UnescapeDataString(
                separatorIndex >= 0
                    ? parameter.Substring(0, separatorIndex)
                    : parameter);

            value = separatorIndex >= 0
                ? Uri.UnescapeDataString(
                    parameter.Substring(separatorIndex + 1).Replace('+', ' '))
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

        // 編集などの操作を除外
        if (key.Equals(
            "action",
            StringComparison.OrdinalIgnoreCase) &&
            !value.Equals("view", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // 履歴・差分などのパラメーターを除外
        return key.Equals("diff", StringComparison.OrdinalIgnoreCase) ||
               key.Equals("oldid", StringComparison.OrdinalIgnoreCase) ||
               key.Equals("curid", StringComparison.OrdinalIgnoreCase);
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

        return EXCLUDED_NAMESPACES.Contains(
            articleTitle.Substring(0, colonIndex).Trim());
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