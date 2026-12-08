// ======================================================
// ForegroundPanelInputHandler.cs
// 作成者   : 高橋一翔
// 作成日時 : 2026-11-27
// 更新日時 : 2026-12-08
// ======================================================

using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// 前景パネルに対する入力を管理する
/// </summary>
public class ForegroundPanelInputHandler : MonoBehaviour
{
    /// <summary>
    /// クリック操作に使用する入力アクション
    /// </summary>
    [Header("入力アクション設定")]
    [SerializeField]
    private InputActionReference _clickAction;

    /// <summary>
    /// 再抽選に使用する入力アクション
    /// </summary>
    [SerializeField]
    private InputActionReference _rerollAction;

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
    /// 入力の購読状態
    /// </summary>
    private bool _isInputEnabled;

    /// <summary>
    /// クリックされたときに発火するイベント
    /// </summary>
    public event Action OnForegroundPanelClicked;

    /// <summary>
    /// 再抽選が要求されたときに発火するイベント
    /// </summary>
    public event Action OnRerollRequested;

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

        // クリック入力を購読
        if (_clickAction != null)
        {
            _clickAction.action.canceled += OnClick;
        }

        // 再抽選入力を購読
        if (_rerollAction != null)
        {
            _rerollAction.action.canceled += OnReroll;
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

        // クリック入力の購読を解除
        if (_clickAction != null)
        {
            _clickAction.action.canceled -= OnClick;
        }

        // 再抽選入力の購読を解除
        if (_rerollAction != null)
        {
            _rerollAction.action.canceled -= OnReroll;
        }

        // 再読み込み入力の状態をリセット
        ResetReloadInput();

        _isInputEnabled = false;
    }

    /// <summary>
    /// クリック入力解放時の処理
    /// </summary>
    private void OnClick(InputAction.CallbackContext context)
    {
        // クリックイベントを発火
        OnForegroundPanelClicked?.Invoke();
    }

    /// <summary>
    /// 再抽選入力解放時の処理
    /// </summary>
    private void OnReroll(InputAction.CallbackContext context)
    {
        // 再抽選イベントを発火
        OnRerollRequested?.Invoke();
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
    /// 再読み込み入力の状態をリセットする
    /// </summary>
    private void ResetReloadInput()
    {
        _reloadHoldTime = 0f;
    }
}