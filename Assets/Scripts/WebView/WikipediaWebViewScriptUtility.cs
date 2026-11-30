// ======================================================
// WikipediaWebViewScriptUtility.cs
// 作成者   : 高橋一翔
// 作成日時 : 2026-11-27
// 更新日時 : 2026-11-27
// ======================================================

using WebViewToolkit;

/// <summary>
/// WikipediaのWebViewに登録するJavaScriptを管理する
/// </summary>
public static class WikipediaWebViewScriptUtility
{
    /// <summary>
    /// WebViewに必要なJavaScriptを登録する
    /// </summary>
    /// <param name="webView">WebViewインスタンス</param>
    /// <returns>登録に成功した場合はtrue</returns>
    public static bool InjectScripts(WebViewInstance webView)
    {
        if (webView == null || webView.IsDestroyed)
        {
            return false;
        }

        return webView.ExecuteScript(GetPageScript());
    }

    /// <summary>
    /// ページに登録するJavaScriptを取得する
    /// </summary>
    /// <returns>登録するJavaScript</returns>
    private static string GetPageScript()
    {
        return @"
        (() => {
            // 訪問済みリンクの色を通常リンクと統一
            if (!document.getElementById('unity-visited-link-style')) {
                const style = document.createElement('style');

                style.id = 'unity-visited-link-style';
                style.textContent = `
                    a:visited {
                        color: var(--color-progressive, #36c) !important;
                    }
                `;

                document.head.appendChild(style);
            }

            // クリックイベントの二重登録を防止
            if (window.__unityClickHandlerInstalled) {
                return;
            }

            // WebViewとの通信機能を確認
            if (!window.chrome?.webview) {
                return;
            }

            // 記事遷移の拒否をUnityに通知
            const rejectNavigation = () => {
                window.chrome.webview.postMessage(
                    'article-navigation-rejected'
                );
            };

            // リンククリックを検知
            document.addEventListener('click', (event) => {
                const target = event.target instanceof Element
                    ? event.target
                    : event.target?.parentElement;

                if (!target) return;

                // クリック対象または親要素からリンクを取得
                const link = target.closest('a[href]');

                if (!link) return;

                // URLを取得
                const url = new URL(link.href);

                // Wikipediaの検索ページへの遷移を禁止
                if (url.pathname === '/w/index.php') {
                    event.preventDefault();
                    event.stopPropagation();

                    // Unityに失敗を通知
                    rejectNavigation();
                    return;
                }

                // UnityへのURL送信を試行
                try {
                    window.chrome.webview.postMessage(link.href);

                    // ブラウザ標準のページ遷移をキャンセル
                    event.preventDefault();
                }
                catch (error) {
                    console.error('UnityへのURL送信に失敗:', error);
                    event.preventDefault();

                    // Unityに失敗を通知
                    rejectNavigation();
                }
            }, true);

            // 検索フォームの送信を禁止
            document.addEventListener('submit', (event) => {
                const form = event.target;

                if (
                    form.action.includes('/w/index.php') ||
                    form.querySelector('input[name=""search""]') !== null
                ) {
                    event.preventDefault();
                    event.stopPropagation();

                    // Unityに失敗を通知
                    rejectNavigation();
                }
            }, true);

            // イベント登録完了
            window.__unityClickHandlerInstalled = true;

            // Unityに登録完了を通知
            window.chrome.webview.postMessage('click-handler-installed');
        })();
    ";
    }
}