// ======================================================
// WikipediaWebViewScriptUtility.cs
// 作成者   : 高橋一翔
// 作成日時 : 2026-11-27
// 更新日時 : 2026-12-01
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
            const webView = window.chrome?.webview;

            if (!webView) {
                return;
            }

            // 除外するリンククラス
            const EXCLUDED_CLASSES = [
                'new',
                'extiw',
                'external',
                'interlanguage-link-target'
            ];

            // 除外するURLパラメーター
            const EXCLUDED_PARAMETERS = [
                'action',
                'diff',
                'oldid',
                'curid',
                'redlink'
            ];

            // 除外する名前空間
            const EXCLUDED_NAMESPACES = new Set([
                '特別', 'special',
                'ノート', 'talk',
                '利用者', 'user',
                '利用者‐トーク', '利用者‐会話',
                'user talk',
                'wikipedia', 'wikipedia‐ノート',
                'wikipedia talk',
                'ファイル', '画像', 'file', 'image', 'media',
                'mediawiki', 'mediawiki‐ノート', 'mediawiki talk',
                'テンプレート', 'template', 'テンプレート‐ノート',
                'template talk',
                'ヘルプ', 'help', 'ヘルプ‐ノート', 'help talk',
                'カテゴリ', 'category', 'カテゴリ‐ノート',
                'category talk',
                'ポータル', 'portal',
                'プロジェクト', 'project',
                'モジュール', 'module',
                'ガジェット', 'gadget',
                'ガジェット定義', 'gadget definition'
            ]);

            // 記事遷移の拒否をUnityに通知
            const rejectNavigation = () => {
                webView.postMessage('article-navigation-rejected');
            };

            // ページ内リンクか判定
            const isSamePageAnchor = (url) => {
                return (
                    url.origin === location.origin &&
                    url.pathname === location.pathname &&
                    url.search === location.search &&
                    url.hash !== ''
                );
            };

            // 通常記事へのリンクか判定
            const isAllowedArticleLink = (link, url) => {
                // 除外対象のリンククラスを確認
                if (EXCLUDED_CLASSES.some(className =>
                    link.classList.contains(className)
                )) {
                    return false;
                }

                // URLの基本形式を確認
                if (
                    url.protocol !== 'https:' ||
                    url.hostname !== 'ja.wikipedia.org' ||
                    url.port !== '' ||
                    !url.pathname.startsWith('/wiki/')
                ) {
                    return false;
                }

                // 除外対象のクエリを確認
                if (EXCLUDED_PARAMETERS.some(parameter =>
                    url.searchParams.has(parameter)
                )) {
                    return false;
                }

                // 記事タイトルを取得
                let title;

                try {
                    title = decodeURIComponent(
                        url.pathname.substring(6)
                    ).replace(/_/g, ' ').trim();
                }
                catch (error) {
                    return false;
                }

                if (!title) {
                    return false;
                }

                // 名前空間を確認
                const separatorIndex = title.indexOf(':');

                if (separatorIndex >= 0) {
                    const namespace = title
                        .substring(0, separatorIndex)
                        .trim()
                        .toLowerCase();

                    if (EXCLUDED_NAMESPACES.has(namespace)) {
                        return false;
                    }
                }

                return true;
            };

            // リンククリックを検知
            document.addEventListener('click', (event) => {
                const target = event.target instanceof Element
                    ? event.target
                    : event.target?.parentElement;

                const link = target?.closest('a[href]');

                if (!link) {
                    return;
                }

                // URLを取得
                let url;

                try {
                    url = new URL(link.href);
                }
                catch (error) {
                    event.preventDefault();
                    event.stopPropagation();
                    event.stopImmediatePropagation();

                    rejectNavigation();
                    return;
                }

                // ページ内リンクは標準動作に任せる
                if (isSamePageAnchor(url)) {
                    return;
                }

                // 通常記事以外へのリンクを拒否
                if (!isAllowedArticleLink(link, url)) {
                    event.preventDefault();
                    event.stopPropagation();
                    event.stopImmediatePropagation();

                    rejectNavigation();
                    return;
                }

                // UnityへのURL送信
                try {
                    webView.postMessage(url.href);
                    event.preventDefault();
                }
                catch (error) {
                    console.error('UnityへのURL送信に失敗:', error);

                    event.preventDefault();
                    event.stopPropagation();
                    event.stopImmediatePropagation();

                    rejectNavigation();
                }
            }, true);

            // 検索フォームの送信を禁止
            document.addEventListener('submit', (event) => {
                const form = event.target;

                if (
                    form.action.includes('/w/index.php') ||
                    form.querySelector('input[name=""search""]')
                ) {
                    event.preventDefault();
                    event.stopPropagation();
                    event.stopImmediatePropagation();

                    rejectNavigation();
                }
            }, true);

            // イベント登録完了
            window.__unityClickHandlerInstalled = true;

            // Unityに登録完了を通知
            webView.postMessage('click-handler-installed');
        })();
    ";
    }
}