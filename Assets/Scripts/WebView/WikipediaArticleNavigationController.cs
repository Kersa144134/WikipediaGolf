// ======================================================
// WikipediaArticleNavigationController.cs
// 作成者   : 高橋一翔
// 作成日時 : 2026-11-27
// 更新日時 : 2026-12-01
// ======================================================

using System;
using WebViewToolkit;
using UnityEngine;

/// <summary>
/// Wikipediaの記事判定とページ遷移を管理する
/// </summary>
public class WikipediaArticleNavigationController
{
    /// <summary>
    /// 記事遷移の種類
    /// </summary>
    private enum NavigationType
    {
        None,
        Article,
        Back,
        Forward
    }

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
    /// WebViewインスタンス
    /// </summary>
    private readonly WebViewInstance _webView;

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
    /// 破棄状態
    /// </summary>
    private bool _isDisposed;

    /// <summary>
    /// 記事遷移の実行中状態
    /// </summary>
    private bool _isNavigationPending;

    /// <summary>
    /// 実行中の遷移種別
    /// </summary>
    private NavigationType _pendingNavigationType;

    /// <summary>
    /// 現在表示している記事のURL
    /// </summary>
    private string _currentArticleUrl;

    /// <summary>
    /// 現在表示している記事タイトル
    /// </summary>
    private string _currentArticleTitle;

    /// <summary>
    /// ページ遷移回数
    /// </summary>
    public int NavigationCount =>
        _navigationCount.NavigationCount;

    /// <summary>
    /// 現在のルート履歴の最新5件
    /// </summary>
    public string RecentHistoryText =>
        _articleHistory.RecentHistoryText;

    /// <summary>
    /// ゲーム全体の遷移履歴
    /// </summary>
    public string GameHistoryText =>
        _articleHistory.GameHistoryText;

    /// <summary>
    /// コンストラクタ
    /// </summary>
    /// <param name="webView">WebViewインスタンス</param>
    public WikipediaArticleNavigationController(WebViewInstance webView)
    {
        _webView = webView;

        _navigationCount = new WikipediaNavigationCount();
        _articleHistory = new ArticleHistoryController();
    }

    /// <summary>
    /// 初期記事を履歴に登録する
    /// </summary>
    /// <param name="url">初期記事のURL</param>
    public void SetInitialArticle(string url)
    {
        TrySetInitialArticle(url);
    }

    /// <summary>
    /// 記事遷移の許可状態を設定する
    /// </summary>
    /// <param name="canNavigate">記事遷移の許可状態</param>
    public void SetCanNavigate(bool canNavigate)
    {
        _canNavigate = canNavigate;
    }

    /// <summary>
    /// ページ読み込み完了時の処理
    /// </summary>
    /// <param name="url">読み込み先URL</param>
    /// <param name="isSuccess">読み込み成功状態</param>
    /// <returns>有効な記事への遷移が完了した場合はtrue</returns>
    public bool OnNavigationCompleted(string url, bool isSuccess)
    {
        if (!isSuccess)
        {
            if (_isNavigationPending)
            {
                CompletePendingNavigation();
                RestoreCurrentArticle();
            }

            return false;
        }

        bool isValidArticle;

        if (_isNavigationPending)
        {
            // 遷移種別に応じて完了処理を実行
            isValidArticle = _pendingNavigationType switch
            {
                NavigationType.Article =>
                    CompleteArticleNavigation(url),

                NavigationType.Back =>
                    CompleteHistoryNavigation(url, true),

                NavigationType.Forward =>
                    CompleteHistoryNavigation(url, false),

                _ => false
            };
        }
        else
        {
            // 初期記事が未登録の場合のみ履歴に追加
            isValidArticle = TrySetInitialArticle(url);
        }

        // ページ読み込み後にJavaScriptを登録
        InjectLinkClickHandler();

        return isValidArticle;
    }

    /// <summary>
    /// JavaScriptから受信したメッセージを処理する
    /// </summary>
    /// <param name="message">受信したメッセージ</param>
    /// <param name="onCompleted">記事判定完了時のコールバック</param>
    /// <returns>メッセージを処理した場合はtrue</returns>
    public bool OnMessageReceived(
        string message,
        Action<bool> onCompleted)
    {
        if (!CanNavigate())
        {
            return false;
        }

        // JavaScriptの登録完了メッセージを処理
        if (message == CLICK_HANDLER_INSTALLED)
        {
            return true;
        }

        // JavaScriptの遷移拒否メッセージを処理
        if (message == ARTICLE_NAVIGATION_REJECTED)
        {
            onCompleted?.Invoke(false);
            return true;
        }

        // 遷移中の二重操作を防止
        if (_isNavigationPending)
        {
            onCompleted?.Invoke(false);
            return true;
        }

        // URLをローカル検証
        if (!TryValidateArticleUrl(message, out GoalArticleData articleData))
        {
            onCompleted?.Invoke(false);
            return true;
        }

        // 同じ記事の場合はジャンプ数と履歴を変更しない
        if (string.Equals(
            _currentArticleTitle,
            articleData.Title,
            StringComparison.OrdinalIgnoreCase))
        {
            _currentArticleUrl = articleData.Url;
            onCompleted?.Invoke(true);
            return true;
        }

        // 記事判定の成功を通知
        onCompleted?.Invoke(true);

        // 遷移待ち状態にする
        BeginPendingNavigation(NavigationType.Article);

        // WebViewで記事遷移を実行
        if (!_webView.NavigateToWikipediaArticle(
            articleData.Url,
            ARTICLE_NAMESPACE_ID))
        {
            CompletePendingNavigation();
        }

        return true;
    }

    /// <summary>
    /// 前の記事へ戻る
    /// </summary>
    /// <returns>戻ることができたか</returns>
    public bool GoBack()
    {
        return TryNavigateHistory(NavigationType.Back);
    }

    /// <summary>
    /// 次の記事へ進む
    /// </summary>
    /// <returns>進むことができたか</returns>
    public bool GoForward()
    {
        return TryNavigateHistory(NavigationType.Forward);
    }

    /// <summary>
    /// 記事判定処理を終了する
    /// </summary>
    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _canNavigate = false;

        CompletePendingNavigation();
    }

    /// <summary>
    /// 初期記事を履歴に登録する
    /// </summary>
    /// <param name="url">初期記事のURL</param>
    /// <returns>登録に成功した場合はtrue</returns>
    private bool TrySetInitialArticle(string url)
    {
        // 登録済みの場合は追加しない
        if (!string.IsNullOrEmpty(_currentArticleTitle))
        {
            return false;
        }

        if (!TryValidateArticleUrl(url, out GoalArticleData articleData))
        {
            Debug.LogWarning(
                $"初期記事のURLが不正です: {url}");

            return false;
        }

        // 初期記事を履歴に登録
        _articleHistory.AddTitle(articleData.Title);

        // 現在の記事情報を更新
        _currentArticleTitle = articleData.Title;
        _currentArticleUrl = articleData.Url;

        return true;
    }

    /// <summary>
    /// 記事URLをローカル検証する
    /// </summary>
    /// <param name="url">検証するURL</param>
    /// <param name="articleData">取得した記事情報</param>
    /// <returns>有効な記事URLの場合はtrue</returns>
    private bool TryValidateArticleUrl(
        string url,
        out GoalArticleData articleData)
    {
        return WikipediaArticleValidator.TryValidateArticleUrl(
            url,
            out articleData);
    }

    /// <summary>
    /// 遷移待ち状態を設定する
    /// </summary>
    /// <param name="navigationType">遷移種別</param>
    private void BeginPendingNavigation(NavigationType navigationType)
    {
        _isNavigationPending = true;
        _pendingNavigationType = navigationType;
    }

    /// <summary>
    /// 履歴を使用して記事遷移する
    /// </summary>
    /// <param name="navigationType">戻る・進むの遷移種別</param>
    /// <returns>遷移要求に成功した場合はtrue</returns>
    private bool TryNavigateHistory(NavigationType navigationType)
    {
        if (!CanNavigate() || _isNavigationPending)
        {
            return false;
        }

        bool canNavigate = navigationType switch
        {
            NavigationType.Back =>
                _articleHistory.CanGoBack && _webView.CanGoBack(),

            NavigationType.Forward =>
                _articleHistory.CanGoForward && _webView.CanGoForward(),

            _ => false
        };

        if (!canNavigate)
        {
            return false;
        }

        // 遷移待ち状態にする
        BeginPendingNavigation(navigationType);

        // WebViewの履歴を使用して遷移
        bool result = navigationType switch
        {
            NavigationType.Back => _webView.GoBack(),
            NavigationType.Forward => _webView.GoForward(),
            _ => false
        };

        if (!result)
        {
            CompletePendingNavigation();
        }

        return result;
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
    /// 通常遷移の完了時に記事を検証する
    /// </summary>
    /// <param name="url">実際の遷移先URL</param>
    /// <returns>有効な記事への遷移が完了した場合はtrue</returns>
    private bool CompleteArticleNavigation(string url)
    {
        if (!TryValidateArticleUrl(url, out GoalArticleData articleData))
        {
            Debug.LogWarning(
                $"通常記事以外への遷移を拒否しました: {url}");

            CompletePendingNavigation();
            RestoreCurrentArticle();
            return false;
        }

        if (!CanNavigate())
        {
            CompletePendingNavigation();
            return false;
        }

        // 同じ記事の場合はジャンプ数と履歴を変更しない
        if (string.Equals(
            _currentArticleTitle,
            articleData.Title,
            StringComparison.OrdinalIgnoreCase))
        {
            CompletePendingNavigation();
            return false;
        }

        // ジャンプ数と記事履歴を更新
        _navigationCount.Increment();
        _articleHistory.AddTitle(articleData.Title);

        // 現在の記事情報を更新
        _currentArticleTitle = articleData.Title;
        _currentArticleUrl = articleData.Url;

        CompletePendingNavigation();

        return true;
    }

    /// <summary>
    /// 戻る・進む操作の遷移完了を処理する
    /// </summary>
    /// <param name="url">実際の遷移先URL</param>
    /// <param name="isBack">戻る操作かどうか</param>
    /// <returns>有効な記事への遷移が完了した場合はtrue</returns>
    private bool CompleteHistoryNavigation(
        string url,
        bool isBack)
    {
        if (!TryValidateArticleUrl(url, out GoalArticleData articleData))
        {
            CompletePendingNavigation();
            RestoreCurrentArticle();
            return false;
        }

        if (!CanNavigate())
        {
            CompletePendingNavigation();
            return false;
        }

        // 記事履歴を移動
        bool isHistoryUpdated = isBack
            ? _articleHistory.GoBack()
            : _articleHistory.GoForward();

        if (!isHistoryUpdated)
        {
            CompletePendingNavigation();
            RestoreCurrentArticle();
            return false;
        }

        // 現在の記事情報を更新
        _currentArticleTitle = articleData.Title;
        _currentArticleUrl = articleData.Url;

        CompletePendingNavigation();

        return true;
    }

    /// <summary>
    /// 遷移待ち状態を解除する
    /// </summary>
    private void CompletePendingNavigation()
    {
        _isNavigationPending = false;
        _pendingNavigationType = NavigationType.None;
    }

    /// <summary>
    /// 現在の記事へ戻す
    /// </summary>
    private void RestoreCurrentArticle()
    {
        if (!CanNavigate() ||
            string.IsNullOrEmpty(_currentArticleUrl))
        {
            return;
        }

        // 現在の記事へ戻す
        if (!_webView.NavigateToWikipediaArticle(
            _currentArticleUrl,
            ARTICLE_NAMESPACE_ID))
        {
            Debug.LogWarning(
                $"直前の記事への復帰に失敗しました: {_currentArticleUrl}");
        }
    }

    /// <summary>
    /// 記事遷移が可能か確認する
    /// </summary>
    /// <returns>記事遷移が可能な場合はtrue</returns>
    private bool CanNavigate()
    {
        return !_isDisposed &&
               _canNavigate &&
               _webView != null &&
               !_webView.IsDestroyed;
    }
}