// ======================================================
// WikipediaWebViewNavigationController.cs
// 作成者   : 高橋一翔
// 作成日時 : 2026-11-26
// 更新日時 : 2026-12-08
// ======================================================

using System;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using WebViewToolkit;

/// <summary>
/// Wikipedia WebViewの生成と各機能を統括する
/// </summary>
public class WikipediaWebViewNavigationController : MonoBehaviour
{
    [Header("デバッグ表示設定")]

    /// <summary>
    /// 読み込み時間の表示を有効にするか
    /// </summary>
    [Tooltip("WebViewの読み込み時間を画面上に表示する")]
    [SerializeField]
    private bool _showNavigationDebug = true;

    /// <summary>
    /// 読み込み時間の表示内容
    /// </summary>
    private string _navigationDebugText = "Navigation: Waiting...";
    
    [Header("WebView表示設定")]

    /// <summary>
    /// Webページの表示先
    /// </summary>
    [Tooltip("WebViewの描画結果を表示するRawImage")]
    [SerializeField]
    private RawImage _webViewImage;

    /// <summary>
    /// WebViewの横幅
    /// </summary>
    [Tooltip("WebViewの描画解像度の横幅")]
    [SerializeField, Min(1)]
    private int _width = 1280;

    /// <summary>
    /// WebViewの高さ
    /// </summary>
    [Tooltip("WebViewの描画解像度の高さ")]
    [SerializeField, Min(1)]
    private int _height = 720;

    [Header("ページ設定")]

    /// <summary>
    /// 初期表示するWikipediaのURL
    /// </summary>
    [Tooltip("WebView生成時に最初に表示するWikipediaのURL")]
    [SerializeField]
    private string _initialUrl =
        "https://ja.wikipedia.org/wiki/メインページ";

    [Header("入力設定")]

    /// <summary>
    /// マウスホイールのスクロール倍率
    /// </summary>
    [Tooltip("マウスホイールによるスクロール量の倍率")]
    [SerializeField, Min(0.0f)]
    private float _scrollSensitivity = 1.0f;

    /// <summary>
    /// ページ読み込み時間の計測用
    /// </summary>
    private readonly Stopwatch _navigationStopwatch = new Stopwatch();

    /// <summary>
    /// 遷移計測番号
    /// </summary>
    private int _navigationSequence;

    /// <summary>
    /// WebViewインスタンス
    /// </summary>
    private WebViewInstance _webView;

    /// <summary>
    /// WebView表示管理クラス
    /// </summary>
    private WikipediaWebViewDisplayController _displayController = new WikipediaWebViewDisplayController();

    /// <summary>
    /// WebView入力管理クラス
    /// </summary>
    private WikipediaWebViewInputController _inputController;

    /// <summary>
    /// Wikipedia記事遷移管理クラス
    /// </summary>
    private WikipediaArticleNavigationController _articleNavigationController;

    /// <summary>
    /// デバッグ表示用のスタイル
    /// </summary>
    private GUIStyle _debugStyle;

    /// <summary>
    /// デバッグ表示の文字サイズ
    /// </summary>
    private const int DEBUG_FONT_SIZE = 16;

    /// <summary>
    /// デバッグ表示の内側の余白
    /// </summary>
    private const int DEBUG_PADDING = 10;

    /// <summary>
    /// デバッグ表示の位置とサイズ
    /// </summary>
    private static readonly Rect DEBUG_RECT = new Rect(10f, 10f, 600f, 100f);

    /// <summary>
    /// ページ遷移回数
    /// </summary>
    public int NavigationCount =>
        _articleNavigationController?.NavigationCount ?? 0;

    /// <summary>
    /// 現在のルート履歴の最新5件
    /// </summary>
    public string RecentHistoryText =>
        _articleNavigationController?.RecentHistoryText ?? string.Empty;

    /// <summary>
    /// ゲーム全体の遷移履歴
    /// </summary>
    public string GameHistoryText =>
        _articleNavigationController?.GameHistoryText ?? string.Empty;

    /// <summary>
    /// 記事への遷移完了イベント
    /// </summary>
    public event Action<string> ArticleNavigated;

    /// <summary>
    /// 記事判定完了イベント
    /// </summary>
    public event Action<bool> ArticleValidationCompleted;

    /// <summary>
    /// WebViewを生成して初期化する
    /// </summary>
    private void Awake()
    {
        // 表示先のRawImageが設定されているか確認
        if (_webViewImage == null)
        {
            UnityEngine.Debug.LogError("RawImageが設定されていません。");
            return;
        }

        if (WebViewManager.Instance == null)
        {
            UnityEngine.Debug.LogError("WebViewManagerが初期化されていません。");
            return;
        }

        // WebViewインスタンスを生成
        _webView = WebViewManager.Instance.CreateWebView(
            width: _width,
            height: _height,
            enableDevTools: false
        );

        // WebViewの生成結果を確認
        if (_webView == null)
        {
            UnityEngine.Debug.LogError("WebViewの生成に失敗しました。");
            return;
        }

        // 各機能の管理クラスを生成
        InitializeControllers();

        // ページ読み込み完了時の処理を登録
        _webView.NavigationCompleted += OnNavigationCompleted;

        // JavaScriptからのメッセージ受信処理を登録
        _webView.MessageReceived += OnMessageReceived;

        // WebViewの描画テクスチャをRawImageに設定
        _webViewImage.texture = _webView.Texture;
    }

    /// <summary>
    /// WebViewを破棄する
    /// </summary>
    private void OnDestroy()
    {
        // 記事判定処理を終了
        _articleNavigationController?.Dispose();
        _articleNavigationController = null;

        if (_webView == null)
        {
            return;
        }

        // イベント登録を解除
        _webView.NavigationCompleted -= OnNavigationCompleted;
        _webView.MessageReceived -= OnMessageReceived;

        // WebViewを破棄
        _webView.Dispose();
        _webView = null;
    }

    /// <summary>
    /// WebViewの描画と表示状態を更新する
    /// </summary>
    private void Update()
    {
        _displayController?.Update();
    }

    /// <summary>
    /// 初期ページを読み込む
    /// </summary>
    /// <returns>読み込み要求に成功した場合はtrue</returns>
    public bool LoadInitialPage()
    {
        if (_webView == null || _webView.IsDestroyed)
        {
            UnityEngine.Debug.LogWarning("WebViewが初期化されていません。");
            return false;
        }

        // 初期ページを読み込む
        bool result = _webView.Navigate(_initialUrl);

        if (!result)
        {
            UnityEngine.Debug.LogWarning(
                $"初期ページの読み込みに失敗しました: {_initialUrl}");
        }

        return result;
    }

    /// <summary>
    /// 記事遷移の許可状態を設定する
    /// </summary>
    /// <param name="canNavigate">記事遷移を許可するか</param>
    public void SetCanNavigate(bool canNavigate)
    {
        _articleNavigationController?.SetCanNavigate(canNavigate);
    }

    /// <summary>
    /// WebViewにスクロール入力を送信する
    /// </summary>
    /// <param name="eventData">ポインターイベント情報</param>
    public void SendScroll(PointerEventData eventData)
    {
        _inputController?.SendScroll(eventData);
    }

    /// <summary>
    /// WebViewにマウスボタン押下を送信する
    /// </summary>
    public void SendPointerDown(PointerEventData eventData)
    {
        _inputController?.SendPointerDown(eventData);
    }

    /// <summary>
    /// WebViewにマウスボタン解放を送信する
    /// </summary>
    public void SendPointerUp(PointerEventData eventData)
    {
        _inputController?.SendPointerUp(eventData);
    }

    /// <summary>
    /// 前のページに戻る
    /// </summary>
    public void GoBack()
    {
        if (_webView == null || _webView.IsDestroyed)
        {
            return;
        }

        // 記事履歴を使用して前の記事へ戻る
        _articleNavigationController?.GoBack();
    }

    /// <summary>
    /// 次のページに進む
    /// </summary>
    /// <returns>進むことができたか</returns>
    public void GoForward()
    {
        if (_webView == null || _webView.IsDestroyed)
        {
            return;
        }

        // 記事履歴を使用して次の記事へ進む
        _articleNavigationController?.GoForward();
    }

    /// <summary>
    /// 各管理クラスを初期化する
    /// </summary>
    private void InitializeControllers()
    {
        // WebView入力管理クラスを生成
        _inputController = new WikipediaWebViewInputController(
            _webViewImage,
            _webView,
            _scrollSensitivity
        );

        // Wikipedia記事遷移管理クラスを生成
        _articleNavigationController =
            new WikipediaArticleNavigationController(_webView);
    }

    /// <summary>
    /// ページ読み込み完了時の処理
    /// </summary>
    /// <param name="url">読み込み先URL</param>
    /// <param name="isSuccess">読み込み成功状態</param>
    private void OnNavigationCompleted(string url, bool isSuccess)
    {
        // 計測を終了
        _navigationStopwatch.Stop();

        // 計測結果を更新
        double elapsedMilliseconds =
            _navigationStopwatch.Elapsed.TotalMilliseconds;

        _navigationDebugText =
            $"Navigation: {(isSuccess ? "Success" : "Failed")}\n" +
            $"Sequence: {_navigationSequence}\n" +
            $"Elapsed: {elapsedMilliseconds:F2} ms\n" +
            $"URL: {url}";

        UnityEngine.Debug.Log(
            $"[WebView] {_navigationDebugText}"
        );

        bool isValidArticle =
            _articleNavigationController?.OnNavigationCompleted(
                url,
                isSuccess
            ) ?? false;

        if (!isValidArticle)
        {
            return;
        }

        ArticleNavigated?.Invoke(url);
    }

    /// <summary>
    /// JavaScriptから受信したメッセージを処理する
    /// </summary>
    /// <param name="message">受信したメッセージ</param>
    private void OnMessageReceived(string message)
    {
        // メッセージ受信ごとに計測をリセット
        StartNavigationMeasurement();

        bool isHandled =
            _articleNavigationController?.OnMessageReceived(
                message,
                HandleArticleValidationCompleted
            ) ?? false;

        // コントローラー側で処理されなかった場合のみ失敗を通知
        if (!isHandled)
        {
            _navigationStopwatch.Stop();

            _navigationDebugText =
                $"Navigation: Rejected\n" +
                $"Sequence: {_navigationSequence}\n" +
                $"Elapsed: {_navigationStopwatch.Elapsed.TotalMilliseconds:F2} ms";

            ArticleValidationCompleted?.Invoke(false);
        }
    }

    /// <summary>
    /// ページ遷移の計測を開始する
    /// </summary>
    private void StartNavigationMeasurement()
    {
        _navigationSequence++;
        _navigationStopwatch.Restart();

        _navigationDebugText = "Navigation: Loading...";

        UnityEngine.Debug.Log(
            $"[WebView] Navigation Start: {_navigationSequence}"
        );
    }

    /// <summary>
    /// 記事判定の完了結果を受け取る
    /// </summary>
    /// <param name="result">記事判定の成功状態</param>
    private void HandleArticleValidationCompleted(bool result)
    {
        ArticleValidationCompleted?.Invoke(result);
    }

    /// <summary>
    /// WebViewのデバッグ情報を画面上に表示する
    /// </summary>
    private void OnGUI()
    {
        // リリースビルドでは表示しない
        if (!_showNavigationDebug ||
            !UnityEngine.Debug.isDebugBuild)
        {
            return;
        }

        // 表示スタイルを初回だけ作成
        // GUI.skinはOnGUIの中でしか参照できないため、ここで作成して使い回す
        if (_debugStyle == null)
        {
            _debugStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = DEBUG_FONT_SIZE,
                alignment = TextAnchor.UpperLeft,
                wordWrap = true,
                padding = new RectOffset(
                    DEBUG_PADDING,
                    DEBUG_PADDING,
                    DEBUG_PADDING,
                    DEBUG_PADDING)
            };

            _debugStyle.normal.textColor = Color.white;
        }

        // 画面左上にデバッグ情報を表示
        GUI.Box(
            DEBUG_RECT,
            _navigationDebugText,
            _debugStyle);
    }
}