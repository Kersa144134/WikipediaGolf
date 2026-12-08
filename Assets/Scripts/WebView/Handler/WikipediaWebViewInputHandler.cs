// ======================================================
// WikipediaWebViewInputHandler.cs
// 作成者   : 高橋一翔
// 作成日時 : 2026-11-26
// 更新日時 : 2026-12-08
// ======================================================

using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Wikipediaの表示領域に対する入力を検知する
/// </summary>
public class WikipediaWebViewInputHandler : MonoBehaviour
{
    /// <summary>
    /// WebViewの入力処理先
    /// </summary>
    [Header("WebView入力設定")]
    [SerializeField]
    private WikipediaWebViewNavigationController _webViewNavigationController;

    /// <summary>
    /// ポインター位置を取得する入力アクション
    /// </summary>
    [Header("入力アクション設定")]
    [SerializeField]
    private InputActionReference _pointAction;

    /// <summary>
    /// クリック操作に使用する入力アクション
    /// </summary>
    [Header("入力アクション設定")]
    [SerializeField]
    private InputActionReference _clickAction;

    /// <summary>
    /// 戻る操作に使用する入力アクション
    /// </summary>
    [SerializeField]
    private InputActionReference _backAction;

    /// <summary>
    /// 進む操作に使用する入力アクション
    /// </summary>
    [SerializeField]
    private InputActionReference _forwardAction;

    /// <summary>
    /// スクロール操作に使用する入力アクション
    /// </summary>
    [SerializeField]
    private InputActionReference _scrollAction;

    /// <summary>
    /// シーン再読み込みに使用する入力アクション
    /// </summary>
    [Header("シーン再読み込み設定")]
    [SerializeField]
    private InputActionReference _reloadAction;

    /// <summary>
    /// シーン再読み込みまでの長押し時間
    /// </summary>
    [Tooltip("シーン再読み込みまでの長押し時間（秒）")]
    [SerializeField]
    private float _reloadHoldTimeLimit = 2f;

    /// <summary>
    /// 再読み込み入力の長押し時間
    /// </summary>
    private float _reloadHoldTime;

    /// <summary>
    /// シーン再読み込みの実行状態
    /// </summary>
    private bool _isReloading;

    /// <summary>
    /// 通常入力の購読状態
    /// </summary>
    private bool _isInputEnabled;

    /// <summary>
    /// 毎フレームの更新処理
    /// </summary>
    private void Update()
    {
        if (!_isInputEnabled || _reloadAction == null || _isReloading)
        {
            return;
        }

        // 再読み込み入力の押下状態を確認
        if (!_reloadAction.action.IsPressed())
        {
            ResetReloadInput();
            return;
        }

        // 長押し時間を更新
        _reloadHoldTime += Time.unscaledDeltaTime;

        // 一定時間押し続けた場合はシーンを再読み込み
        if (_reloadHoldTime >= _reloadHoldTimeLimit)
        {
            ReloadScene();
        }
    }

    /// <summary>
    /// オブジェクト破棄時に入力アクションの購読を解除する
    /// </summary>
    private void OnDestroy()
    {
        // 入力アクションはシーンをまたいで残るため、破棄済みのハンドラーが呼ばれないよう自身で解除する
        StopInput();
    }

    /// <summary>
    /// 入力アクションの購読を開始する
    /// </summary>
    public void StartInput()
    {
        if (_isInputEnabled)
        {
            return;
        }

        if (_clickAction != null)
        {
            _clickAction.action.started += OnClick;
            _clickAction.action.canceled += OnClick;
        }

        if (_backAction != null)
        {
            _backAction.action.performed += OnBack;
        }

        if (_forwardAction != null)
        {
            _forwardAction.action.performed += OnForward;
        }

        if (_scrollAction != null)
        {
            _scrollAction.action.performed += OnScroll;
        }

        // 再読み込み入力を有効化
        if (_reloadAction != null && !_reloadAction.action.enabled)
        {
            _reloadAction.action.Enable();
        }

        _isInputEnabled = true;
    }

    /// <summary>
    /// 入力アクションの購読を解除する
    /// </summary>
    public void StopInput()
    {
        if (!_isInputEnabled)
        {
            return;
        }

        if (_clickAction != null)
        {
            _clickAction.action.started -= OnClick;
            _clickAction.action.canceled -= OnClick;
        }

        if (_backAction != null)
        {
            _backAction.action.performed -= OnBack;
        }

        if (_forwardAction != null)
        {
            _forwardAction.action.performed -= OnForward;
        }

        if (_scrollAction != null)
        {
            _scrollAction.action.performed -= OnScroll;
        }

        // 再読み込み入力の状態をリセット
        ResetReloadInput();

        _isInputEnabled = false;
    }

    /// <summary>
    /// 戻る入力で前のページに戻る
    /// </summary>
    private void OnBack(InputAction.CallbackContext context)
    {
        _webViewNavigationController?.GoBack();
    }

    /// <summary>
    /// 進む入力で次のページに進む
    /// </summary>
    private void OnForward(InputAction.CallbackContext context)
    {
        _webViewNavigationController?.GoForward();
    }

    /// <summary>
    /// 現在のシーンを再読み込みする
    /// </summary>
    private void ReloadScene()
    {
        if (_isReloading)
        {
            return;
        }

        _isReloading = true;

        // 現在のシーンを再読み込み
        SceneManager.LoadScene(
            SceneManager.GetActiveScene().buildIndex);
    }

    /// <summary>
    /// クリック操作をWebViewに送信する
    /// </summary>
    private void OnClick(InputAction.CallbackContext context)
    {
        if (_webViewNavigationController == null ||
            _pointAction == null ||
            EventSystem.current == null)
        {
            return;
        }

        // 押下・解放以外の入力を無視
        if (!context.started && !context.canceled)
        {
            return;
        }

        // 現在のポインター位置を取得
        Vector2 pointerPosition =
            _pointAction.action.ReadValue<Vector2>();

        // クリックイベントを作成
        PointerEventData eventData =
            new PointerEventData(EventSystem.current)
            {
                position = pointerPosition
            };

        if (context.started)
        {
            // マウスボタン押下を送信
            _webViewNavigationController.SendPointerDown(eventData);
        }
        else if (context.canceled)
        {
            // マウスボタン解放を送信
            _webViewNavigationController.SendPointerUp(eventData);
        }
    }

    /// <summary>
    /// スクロール操作をWebViewに送信する
    /// </summary>
    private void OnScroll(InputAction.CallbackContext context)
    {
        if (_webViewNavigationController == null ||
            _pointAction == null ||
            EventSystem.current == null)
        {
            return;
        }

        // 現在のポインター位置とスクロール量を取得
        Vector2 pointerPosition =
            _pointAction.action.ReadValue<Vector2>();

        Vector2 scrollDelta = context.ReadValue<Vector2>();

        // スクロールイベントを作成
        PointerEventData eventData =
            new PointerEventData(EventSystem.current)
            {
                position = pointerPosition,
                scrollDelta = scrollDelta
            };

        _webViewNavigationController.SendScroll(eventData);
    }

    /// <summary>
    /// 再読み込み入力の状態をリセットする
    /// </summary>
    private void ResetReloadInput()
    {
        _reloadHoldTime = 0f;
    }
}