// ======================================================
// WikipediaWebViewInputController.cs
// 作成者   : 高橋一翔
// 作成日時 : 2026-11-27
// 更新日時 : 2026-11-27
// ======================================================

using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using WebViewToolkit;
using WebViewToolkit.Native;

/// <summary>
/// Wikipedia WebViewへの入力を管理する
/// </summary>
public class WikipediaWebViewInputController
{
    /// <summary>
    /// WebViewの表示先
    /// </summary>
    private readonly RawImage _webViewImage;

    /// <summary>
    /// WebViewインスタンス
    /// </summary>
    private readonly WebViewInstance _webView;

    /// <summary>
    /// スクロール感度
    /// </summary>
    private readonly float _scrollSensitivity;

    /// <summary>
    /// コンストラクタ
    /// </summary>
    /// <param name="webViewImage">WebViewの表示先</param>
    /// <param name="webView">WebViewインスタンス</param>
    /// <param name="scrollSensitivity">スクロール感度</param>
    public WikipediaWebViewInputController(
        RawImage webViewImage,
        WebViewInstance webView,
        float scrollSensitivity)
    {
        _webViewImage = webViewImage;
        _webView = webView;
        _scrollSensitivity = scrollSensitivity;
    }

    /// <summary>
    /// WebViewにマウスボタン押下を送信する
    /// </summary>
    /// <param name="eventData">ポインターイベント情報</param>
    public void SendPointerDown(PointerEventData eventData)
    {
        if (!CanSendInput() || eventData == null)
        {
            return;
        }

        if (!TryGetNormalizedPosition(
            eventData.position,
            eventData.pressEventCamera,
            out Vector2 normalizedPosition))
        {
            return;
        }

        // マウスボタン押下を送信
        if (!_webView.SendMouseEvent(
            MouseEventType.Down,
            MouseButton.Left,
            normalizedPosition.x,
            normalizedPosition.y,
            0))
        {
            Debug.LogWarning("WebViewへのクリック押下に失敗しました。");
        }
    }

    /// <summary>
    /// WebViewにマウスボタン解放を送信する
    /// </summary>
    /// <param name="eventData">ポインターイベント情報</param>
    public void SendPointerUp(PointerEventData eventData)
    {
        if (!CanSendInput() || eventData == null)
        {
            return;
        }

        if (!TryGetNormalizedPosition(
            eventData.position,
            eventData.pressEventCamera,
            out Vector2 normalizedPosition))
        {
            return;
        }

        // マウスボタン解放を送信
        if (!_webView.SendMouseEvent(
            MouseEventType.Up,
            MouseButton.Left,
            normalizedPosition.x,
            normalizedPosition.y,
            0))
        {
            Debug.LogWarning("WebViewへのクリック解放に失敗しました。");
        }
    }

    /// <summary>
    /// WebViewにスクロール入力を送信する
    /// </summary>
    /// <param name="eventData">ポインターイベント情報</param>
    public void SendScroll(PointerEventData eventData)
    {
        if (!CanSendInput() || eventData == null)
        {
            return;
        }

        if (!TryGetNormalizedPosition(
            eventData.position,
            eventData.enterEventCamera,
            out Vector2 normalizedPosition))
        {
            return;
        }

        // WebViewにホイールイベントを送信
        bool result = _webView.SendMouseEvent(
            MouseEventType.Wheel,
            MouseButton.None,
            normalizedPosition.x,
            normalizedPosition.y,
            eventData.scrollDelta.y * _scrollSensitivity
        );

        if (!result)
        {
            Debug.LogWarning("WebViewへのスクロール入力に失敗しました。");
        }
    }

    /// <summary>
    /// WebViewに入力できる状態か確認する
    /// </summary>
    /// <returns>入力可能な場合はtrue</returns>
    private bool CanSendInput()
    {
        return _webViewImage != null &&
               _webView != null &&
               !_webView.IsDestroyed;
    }

    /// <summary>
    /// 画面座標をWebView用の正規化座標に変換する
    /// </summary>
    /// <param name="screenPosition">画面座標</param>
    /// <param name="eventCamera">イベントカメラ</param>
    /// <param name="normalizedPosition">変換後の座標</param>
    /// <returns>変換に成功した場合はtrue</returns>
    private bool TryGetNormalizedPosition(
        Vector2 screenPosition,
        Camera eventCamera,
        out Vector2 normalizedPosition)
    {
        normalizedPosition = Vector2.zero;

        RectTransform rectTransform = _webViewImage.rectTransform;

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
            rectTransform,
            screenPosition,
            eventCamera,
            out Vector2 localPoint))
        {
            return false;
        }

        Rect rect = rectTransform.rect;

        if (rect.width <= 0 || rect.height <= 0)
        {
            return false;
        }

        // RawImage内の座標を0～1に正規化
        float normalizedX = Mathf.Clamp01(
            (localPoint.x - rect.xMin) / rect.width
        );

        // UnityとWebViewのY座標の向きを合わせる
        float normalizedY = Mathf.Clamp01(
            (rect.yMax - localPoint.y) / rect.height
        );

        normalizedPosition = new Vector2(
            normalizedX,
            normalizedY
        );

        return true;
    }
}