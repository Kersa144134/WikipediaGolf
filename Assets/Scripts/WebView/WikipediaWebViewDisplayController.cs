// ======================================================
// WikipediaWebViewDisplayController.cs
// 作成者   : 高橋一翔
// 作成日時 : 2026-11-27
// 更新日時 : 2026-11-27
// ======================================================

using UnityEngine;
using WebViewToolkit;

/// <summary>
/// WikipediaのWebView表示と色味を管理する
/// </summary>
public class WikipediaWebViewDisplayController
{
    /// <summary>
    /// WebViewインスタンス
    /// </summary>
    private readonly WebViewInstance _webView;

    /// <summary>
    /// 表示管理クラスを生成する
    /// </summary>
    public WikipediaWebViewDisplayController(
        WebViewInstance webView)
    {
        _webView = webView;
    }

    /// <summary>
    /// WebViewの描画を更新する
    /// </summary>
    public void Update()
    {
        WebViewManager.Instance?.Tick();
    }
}