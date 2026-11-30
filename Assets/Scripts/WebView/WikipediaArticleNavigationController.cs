// ======================================================
// WikipediaArticleNavigationController.cs
// 作成者   : 高橋一翔
// 作成日時 : 2026-11-27
// 更新日時 : 2026-11-27
// ======================================================

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using WebViewToolkit;

/// <summary>
/// Wikipediaの記事判定とページ遷移を管理する
/// </summary>
public class WikipediaArticleNavigationController
{
    /// <summary>
    /// WebViewインスタンス
    /// </summary>
    private readonly WebViewInstance _webView;

    /// <summary>
    /// コルーチン実行元
    /// </summary>
    private readonly MonoBehaviour _coroutineRunner;

    /// <summary>
    /// ページ遷移回数の管理クラス
    /// </summary>
    private readonly WikipediaNavigationCount _navigationCount;

    /// <summary>
    /// 記事履歴の管理クラス
    /// </summary>
    private readonly ArticleHistoryController _articleHistory;

    /// <summary>
    /// 記事遷移の許可状態
    /// </summary>
    private bool _canNavigate;

    /// <summary>
    /// クリックイベントの登録状態
    /// </summary>
    private bool _isClickHandlerInstalled;

    /// <summary>
    /// 検証済み記事のキャッシュ
    /// キーは遷移元の記事タイトル、値はAPIで確定した記事タイトル
    /// </summary>
    private readonly Dictionary<string, string> _validatedArticles =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// ページ遷移回数
    /// </summary>
    public int NavigationCount =>
        _navigationCount.NavigationCount;

    /// <summary>
    /// 現在のルート履歴の最新5件
    /// </summary>
    public string RecentHistoryText =>
        _articleHistory?.RecentHistoryText ?? string.Empty;

    /// <summary>
    /// ゲーム全体の遷移履歴
    /// </summary>
    public string GameHistoryText =>
        _articleHistory?.GameHistoryText ?? string.Empty;

    /// <summary>
    /// 記事判定中のコルーチン
    /// </summary>
    private Coroutine _articleValidationCoroutine;

    /// <summary>
    /// Wikipedia APIのURL
    /// </summary>
    private const string API_URL =
        "https://ja.wikipedia.org/w/api.php";

    /// <summary>
    /// 通常記事の名前空間ID
    /// </summary>
    private const int ARTICLE_NAMESPACE_ID = 0;

    /// <summary>
    /// JavaScriptから受信する登録完了メッセージ
    /// </summary>
    private const string CLICK_HANDLER_INSTALLED =
        "click-handler-installed";

    /// <summary>
    /// 記事遷移失敗メッセージ
    /// </summary>
    private const string ARTICLE_NAVIGATION_REJECTED =
        "article-navigation-rejected";

    /// <summary>
    /// コンストラクタ
    /// </summary>
    /// <param name="webView">WebViewインスタンス</param>
    /// <param name="coroutineRunner">コルーチン実行元</param>
    public WikipediaArticleNavigationController(
        WebViewInstance webView,
        MonoBehaviour coroutineRunner)
    {
        _webView = webView;
        _coroutineRunner = coroutineRunner;

        _navigationCount = new WikipediaNavigationCount();
        _articleHistory = new ArticleHistoryController();
    }

    /// <summary>
    /// 初期記事を履歴に登録する
    /// </summary>
    /// <param name="url">初期記事のURL</param>
    public void SetInitialArticle(string url)
    {
        if (!WikipediaUrlUtility.TryGetArticleTitle(
            url,
            out string articleTitle))
        {
            Debug.LogWarning(
                $"初期記事のURLが不正です: {url}");
            return;
        }

        // 初期記事を履歴に登録
        _articleHistory.AddTitle(articleTitle);
    }

    /// <summary>
    /// 記事遷移の許可状態を設定する
    /// </summary>
    public void SetCanNavigate(bool canNavigate)
    {
        _canNavigate = canNavigate;
    }

    /// <summary>
    /// ページ読み込み完了時の処理
    /// </summary>
    /// <param name="url">読み込み先URL</param>
    /// <param name="isSuccess">読み込み成功状態</param>
    public void OnNavigationCompleted(string url, bool isSuccess)
    {
        if (!isSuccess)
        {
            return;
        }

        // クリックイベントの登録状態をリセット
        _isClickHandlerInstalled = false;

        // 初期記事が未登録の場合は履歴に追加
        if (string.IsNullOrEmpty(RecentHistoryText))
        {
            SetInitialArticle(url);
        }

        // JavaScriptを登録
        InjectLinkClickHandler();
    }

    /// <summary>
    /// JavaScriptから受信したメッセージを処理する
    /// </summary>
    /// <param name="message">受信したメッセージ</param>
    /// <param name="onCompleted">記事判定の完了結果</param>
    /// <returns>記事判定を開始できた場合はtrue</returns>
    public bool OnMessageReceived(
        string message,
        Action<bool> onCompleted)
    {
        // JavaScript側で拒否された記事遷移を処理
        if (message == ARTICLE_NAVIGATION_REJECTED)
        {
            onCompleted?.Invoke(false);
            return true;
        }
        
        // 登録完了メッセージを処理
        if (message == CLICK_HANDLER_INSTALLED)
        {
            _isClickHandlerInstalled = true;
            return true;
        }

        if (!_isClickHandlerInstalled)
        {
            // 登録状態は診断用とし、URL処理は継続する
            Debug.LogWarning("クリックイベントの登録完了通知より先にURLを受信しました。");
        }

        if (!CanNavigate())
        {
            Debug.LogWarning("記事遷移が許可されていません。");
            return false;
        }

        // URLの基本形式を確認
        if (!WikipediaUrlUtility.TryGetArticleTitle(
            message,
            out string articleTitle))
        {
            Debug.Log($"記事URLではないため遷移を禁止しました: {message}");
            return false;
        }

        // 前回の判定が完了していない場合は重複処理を防止
        if (_articleValidationCoroutine != null)
        {
            Debug.Log($"記事判定中のためクリックを無視しました: {articleTitle}");
            return false;
        }

        // 検証済み記事の場合はAPI通信を省略
        if (_validatedArticles.TryGetValue(
            articleTitle,
            out string cachedTitle))
        {
            bool result = NavigateValidatedArticle(
                message,
                cachedTitle);

            onCompleted?.Invoke(result);
            return result;
        }

        // Wikipedia APIによる記事判定を開始
        _articleValidationCoroutine =
            _coroutineRunner.StartCoroutine(
                RequestArticleValidation(
                    message,
                    articleTitle,
                    onCompleted));

        // コルーチンを開始できたか確認
        if (_articleValidationCoroutine == null)
        {
            Debug.LogWarning("記事判定コルーチンを開始できませんでした。");
            return false;
        }

        return true;
    }

    /// <summary>
    /// 前の記事へ戻る
    /// </summary>
    /// <returns>戻ることができたか</returns>
    public bool GoBack()
    {
        if (!CanNavigate() ||
            !_articleHistory.TryGetPreviousTitle(out string previousTitle))
        {
            return false;
        }

        // 戻り先の記事URLを生成
        string previousUrl =
            $"https://ja.wikipedia.org/wiki/{Uri.EscapeDataString(previousTitle.Replace(' ', '_'))}";

        // 通常記事への遷移を実行
        if (!_webView.NavigateToWikipediaArticle(
            previousUrl,
            ARTICLE_NAMESPACE_ID))
        {
            return false;
        }

        // WebViewの遷移要求に成功した場合のみ履歴を戻す
        return _articleHistory.GoBack();
    }

    /// <summary>
    /// 記事判定処理を終了する
    /// </summary>
    public void Dispose()
    {
        StopArticleValidation();
    }

    /// <summary>
    /// WebView内のJavaScriptを登録する
    /// </summary>
    private void InjectLinkClickHandler()
    {
        if (!WikipediaWebViewScriptUtility.InjectScripts(_webView))
        {
            Debug.LogWarning(
                "WikipediaのJavaScript登録に失敗しました。");
        }
    }

    /// <summary>
    /// Wikipedia APIで記事情報を取得する
    /// </summary>
    /// <param name="url">遷移先URL</param>
    /// <param name="articleTitle">記事名</param>
    /// <param name="onCompleted">記事判定の完了結果</param>
    private IEnumerator RequestArticleValidation(
        string url,
        string articleTitle,
        Action<bool> onCompleted)
    {
        const int MAX_RETRY_COUNT = 3;
        bool result = false;

        // Wikipedia APIのリクエストURLを作成
        string requestUrl =
            $"{API_URL}?action=query" +
            $"&titles={UnityWebRequest.EscapeURL(articleTitle)}" +
            "&redirects=1&format=json&formatversion=2";

        for (int attempt = 0; attempt < MAX_RETRY_COUNT; attempt++)
        {
            using (UnityWebRequest request = UnityWebRequest.Get(requestUrl))
            {
                // アプリケーションを識別できるUser-Agentを設定
                request.SetRequestHeader(
                    "User-Agent",
                    "WikipediaGolfGame/1.0");

                yield return request.SendWebRequest();

                if (request.result == UnityWebRequest.Result.Success)
                {
                    // APIレスポンスを解析
                    WikipediaApiResponse response = null;

                    try
                    {
                        response = JsonUtility.FromJson<WikipediaApiResponse>(
                            request.downloadHandler.text);
                    }
                    catch (Exception exception)
                    {
                        Debug.LogWarning(
                            $"Wikipedia APIの解析に失敗しました: {exception.Message}");
                    }

                    result = ValidateArticle(
                        url,
                        articleTitle,
                        response);

                    break;
                }

                // 429の場合は待機して再試行
                if (request.responseCode == 429 &&
                    attempt < MAX_RETRY_COUNT - 1)
                {
                    float waitTime = Mathf.Pow(2f, attempt + 1);

                    Debug.LogWarning(
                        $"Wikipedia APIのアクセス制限に達しました。{waitTime}秒後に再試行します。");

                    yield return new WaitForSecondsRealtime(waitTime);
                    continue;
                }

                Debug.LogWarning(
                    $"Wikipedia API通信に失敗しました: {request.error}");

                break;
            }
        }

        // コルーチンの実行状態をリセット
        _articleValidationCoroutine = null;

        // 判定結果を通知
        onCompleted?.Invoke(result);
    }

    /// <summary>
    /// APIレスポンスから通常記事か判定して遷移させる
    /// </summary>
    /// <param name="url">遷移先URL</param>
    /// <param name="articleTitle">記事名</param>
    /// <param name="response">Wikipedia APIのレスポンス</param>
    /// <returns>記事判定と遷移に成功した場合はtrue</returns>
    private bool ValidateArticle(
        string url,
        string articleTitle,
        WikipediaApiResponse response)
    {
        // ページ情報の取得結果を確認
        if (response?.query?.pages == null ||
            response.query.pages.Length == 0 ||
            response.query.pages[0] == null)
        {
            Debug.LogWarning(
                "Wikipedia APIからページ情報を取得できませんでした。");
            return false;
        }

        WikipediaPageData page = response.query.pages[0];

        // 通常記事以外への遷移を禁止
        if (page.ns != ARTICLE_NAMESPACE_ID)
        {
            Debug.Log(
                $"通常記事以外のため遷移を禁止しました: {url}");
            return false;
        }

        if (!CanNavigate())
        {
            return false;
        }

        // APIから取得した記事タイトルを使用
        string resolvedTitle = string.IsNullOrWhiteSpace(page.title)
            ? articleTitle
            : page.title;

        // 通常記事への遷移
        if (!NavigateValidatedArticle(url, resolvedTitle))
        {
            return false;
        }

        // 検証済み記事としてキャッシュ
        _validatedArticles[articleTitle] = resolvedTitle;

        return true;
    }

    /// <summary>
    /// 検証済みの通常記事へ遷移する
    /// </summary>
    /// <param name="url">遷移先URL</param>
    /// <param name="articleTitle">記事タイトル</param>
    /// <returns>遷移に成功した場合はtrue</returns>
    private bool NavigateValidatedArticle(
        string url,
        string articleTitle)
    {
        // 記事遷移が可能か確認
        if (!CanNavigate())
        {
            return false;
        }

        // 通常記事への遷移を実行
        if (!_webView.NavigateToWikipediaArticle(
            url,
            ARTICLE_NAMESPACE_ID))
        {
            Debug.LogWarning(
                $"通常記事への遷移に失敗しました: {url}");
            return false;
        }

        // ページ遷移回数を加算
        _navigationCount.Increment();

        // 記事履歴に追加
        _articleHistory.AddTitle(articleTitle);

        return true;
    }

    /// <summary>
    /// 記事遷移が可能か確認する
    /// </summary>
    /// <returns>記事遷移が可能な場合はtrue</returns>
    private bool CanNavigate()
    {
        return _canNavigate &&
               _webView != null &&
               !_webView.IsDestroyed &&
               _coroutineRunner != null;
    }

    /// <summary>
    /// 記事判定中のコルーチンを停止する
    /// </summary>
    private void StopArticleValidation()
    {
        if (_articleValidationCoroutine == null)
        {
            return;
        }

        if (_coroutineRunner != null)
        {
            _coroutineRunner.StopCoroutine(
                _articleValidationCoroutine);
        }

        _articleValidationCoroutine = null;
    }

    /// <summary>
    /// Wikipedia APIのレスポンス
    /// </summary>
    [Serializable]
    private class WikipediaApiResponse
    {
        public WikipediaQueryData query;
    }

    /// <summary>
    /// Wikipedia APIのクエリ情報
    /// </summary>
    [Serializable]
    private class WikipediaQueryData
    {
        public WikipediaPageData[] pages;
    }

    /// <summary>
    /// Wikipediaのページ情報
    /// </summary>
    [Serializable]
    private class WikipediaPageData
    {
        public int ns;
        public string title;
    }
}