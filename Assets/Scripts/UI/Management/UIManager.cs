// ======================================================
// UIManager.cs
// 作成者   : 高橋一翔
// 作成日時 : 2026-11-27
// 更新日時 : 2026-12-08
// ======================================================

using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;
using UniRx;

/// <summary>
/// ゲーム中のUI表示を管理する
/// </summary>
public class UIManager : MonoBehaviour
{
    [Header("管理クラス")]

    /// <summary>
    /// ゲーム全体の進行を管理するクラス
    /// </summary>
    [Tooltip("ゲーム全体の進行を管理するクラス")]
    [SerializeField]
    private GameManager _gameManager;

    /// <summary>
    /// Wikipedia WebViewの表示と入力を管理するクラス
    /// </summary>
    [Tooltip("Wikipedia WebViewの管理クラス")]
    [SerializeField]
    private WikipediaWebViewNavigationController
        _webViewNavigationController;

    [Header("ゲーム情報")]

    /// <summary>
    /// ゴール記事タイトルを表示するテキスト
    /// </summary>
    [Tooltip("目標記事タイトルの表示")]
    [SerializeField]
    private TextMeshProUGUI _goalArticleTitleText;

    /// <summary>
    /// 残り時間を表示するテキスト
    /// </summary>
    [Tooltip("残り時間の表示")]
    [SerializeField]
    private TextMeshProUGUI _remainingTimeText;

    /// <summary>
    /// ページ遷移回数を表示するテキスト
    /// </summary>
    [Tooltip("ページ遷移回数の表示")]
    [SerializeField]
    private TextMeshProUGUI _navigationCountText;

    /// <summary>
    /// 現在の記事履歴を表示するテキスト
    /// </summary>
    [Tooltip("現在の記事履歴の表示")]
    [SerializeField]
    private TextMeshProUGUI _currentHistoryText;

    [Header("アウトゲームUI")]

    /// <summary>
    /// WebViewの前景に表示するパネル
    /// </summary>
    [Tooltip("前景パネル")]
    [SerializeField]
    private Image _foregroundPanel;

    /// <summary>
    /// ミッション内容を表示するテキスト
    /// </summary>
    [Tooltip("ミッション内容の表示")]
    [SerializeField]
    private TextMeshProUGUI _missionText;

    /// <summary>
    /// ゲーム全体の遷移履歴を表示するテキスト
    /// </summary>
    [Tooltip("ゲーム全体の遷移履歴の表示")]
    [SerializeField]
    private TextMeshProUGUI _gameHistoryText;

    [Header("状態アイコン設定")]

    /// <summary>
    /// 状態アイコンを表示する画像
    /// </summary>
    [Tooltip("ゲーム状態を表示するImage")]
    [SerializeField]
    private Image _statusIconImage;

    /// <summary>
    /// 通常時のアイコン設定
    /// </summary>
    [Tooltip("通常時のアイコン設定")]
    [SerializeField]
    private StatusIconData _normalIcon;

    /// <summary>
    /// ゲームクリア時のアイコン設定
    /// </summary>
    [Tooltip("ゲームクリア時のアイコン設定")]
    [SerializeField]
    private StatusIconData _clearIcon;

    /// <summary>
    /// ピンチ時のアイコン設定
    /// </summary>
    [Tooltip("ピンチ時のアイコン設定")]
    [SerializeField]
    private StatusIconData _pinchIcon;

    /// <summary>
    /// ゲームオーバー時のアイコン設定
    /// </summary>
    [Tooltip("ゲームオーバー時のアイコン設定")]
    [SerializeField]
    private StatusIconData _gameOverIcon;

    [Header("記事判定アイコン設定")]

    /// <summary>
    /// 記事判定結果を表示する画像
    /// </summary>
    [Tooltip("記事判定結果を表示するImage")]
    [SerializeField]
    private Image _articleValidationIconImage;

    /// <summary>
    /// 記事判定成功時のスプライト
    /// </summary>
    [Tooltip("記事判定成功時のスプライト")]
    [SerializeField]
    private Sprite _successIcon;

    /// <summary>
    /// 記事判定失敗時のスプライト
    /// </summary>
    [Tooltip("記事判定失敗時のスプライト")]
    [SerializeField]
    private Sprite _failureIcon;

    /// <summary>
    /// イベント購読管理
    /// </summary>
    private CompositeDisposable _disposables;

    /// <summary>
    /// 記事判定アイコンのフェード処理
    /// </summary>
    private Coroutine _articleIconFadeCoroutine;

    /// <summary>
    /// 前回表示したページ遷移回数
    /// </summary>
    private int _previousNavigationCount = -1;

    /// <summary>
    /// 前回表示した残り時間
    /// </summary>
    private int _previousRemainingSeconds = -1;

    /// <summary>
    /// 前回表示した現在のルート履歴
    /// </summary>
    private string _previousCurrentHistory;

    /// <summary>
    /// 前回表示した状態アイコン
    /// </summary>
    private Sprite _previousStatusIcon;

    /// <summary>
    /// 記事判定アイコンの表示維持時間
    /// </summary>
    private const float ARTICLE_ICON_DISPLAY_DURATION = 0.4f;

    /// <summary>
    /// 記事判定アイコンのフェード時間
    /// </summary>
    private const float ARTICLE_ICON_FADE_DURATION = 0.1f;

    /// <summary>
    /// 有効化時の処理
    /// </summary>
    private void OnEnable()
    {
        // イベント購読管理を初期化
        _disposables = new CompositeDisposable();

        // ゲーム開始イベントを購読
        MessageBroker.Default
            .Receive<GameStartedMessage>()
            .Subscribe(OnGameStarted)
            .AddTo(_disposables);

        // ゲーム終了イベントを購読
        MessageBroker.Default
            .Receive<GameEndedMessage>()
            .Subscribe(OnGameEnded)
            .AddTo(_disposables);

        // ゴール記事タイトル変更イベントを購読
        MessageBroker.Default
            .Receive<GoalArticleTitleChangedMessage>()
            .Subscribe(OnGoalArticleTitleChanged)
            .AddTo(_disposables);

        // 記事遷移完了イベントを購読
        MessageBroker.Default
            .Receive<ArticleNavigationCompletedMessage>()
            .Subscribe(OnArticleNavigationCompleted)
            .AddTo(_disposables);

        if (_webViewNavigationController != null)
        {
            // 記事判定完了イベントを購読
            _webViewNavigationController.ArticleValidationCompleted
                += OnArticleValidationCompleted;
        }
    }

    /// <summary>
    /// 無効化時の処理
    /// </summary>
    private void OnDisable()
    {
        // イベント購読を解除
        _disposables?.Dispose();
        _disposables = null;

        if (_webViewNavigationController != null)
        {
            // 記事判定完了イベントの購読を解除
            _webViewNavigationController.ArticleValidationCompleted
                -= OnArticleValidationCompleted;
        }

        // フェード処理を停止
        if (_articleIconFadeCoroutine != null)
        {
            StopCoroutine(_articleIconFadeCoroutine);
            _articleIconFadeCoroutine = null;
        }
    }

    /// <summary>
    /// 初期化処理
    /// </summary>
    private void Start()
    {
        // 記事判定アイコンを初期化
        if (_articleValidationIconImage != null)
        {
            SetArticleIconAlpha(0f);

            // マウス操作を妨げないようにする
            _articleValidationIconImage.raycastTarget = false;
        }

        // 初期UIを更新
        InitializeUI();
    }

    /// <summary>
    /// 毎フレームの更新処理
    /// </summary>
    private void Update()
    {
        // 残り時間を更新
        UpdateRemainingTimeUI();

        // ピンチ状態を監視
        UpdateStatusIcon();
    }

    /// <summary>
    /// 初期UIを設定する
    /// </summary>
    private void InitializeUI()
    {
        if (_gameManager == null)
        {
            return;
        }

        // ゲーム情報を初期表示
        UpdateGameSettingsUI();
        UpdateMissionUI();
        UpdateRemainingTimeUI();
        UpdateNavigationUI();
        UpdateArticleUI();
        UpdateStatusIcon();

        // ゲーム開始前のUIを設定
        bool isGameActive = _gameManager.IsGameActive;
        bool isGameFinished =
            _gameManager.IsGameOver ||
            _gameManager.IsGameClear;

        SetForegroundPanelEnabled(!isGameActive);
        SetMissionUIEnabled(!isGameActive && !isGameFinished);
        SetResultUIEnabled(isGameFinished);

        // ゲーム終了済みの場合は履歴を表示
        if (isGameFinished)
        {
            UpdateGameHistoryUI();
        }
    }

    /// <summary>
    /// ゲーム開始時の処理
    /// </summary>
    /// <param name="message">ゲーム開始メッセージ</param>
    private void OnGameStarted(GameStartedMessage message)
    {
        // UIを非表示
        SetForegroundPanelEnabled(false);
        SetMissionUIEnabled(false);
        SetResultUIEnabled(false);

        // ゲーム履歴を初期化
        if (_gameHistoryText != null)
        {
            _gameHistoryText.SetText(string.Empty);
        }

        // 表示キャッシュを初期化
        _previousNavigationCount = -1;
        _previousRemainingSeconds = -1;
        _previousCurrentHistory = null;
        _previousStatusIcon = null;

        // ゲーム情報を更新
        UpdateGameSettingsUI();
        UpdateNavigationUI();
        UpdateArticleUI();
        UpdateStatusIcon();
    }

    /// <summary>
    /// ゲーム終了時の処理
    /// </summary>
    /// <param name="message">ゲーム終了メッセージ</param>
    private void OnGameEnded(GameEndedMessage message)
    {
        // ゲーム設定情報を更新
        UpdateGameSettingsUI();

        // 前景パネルを表示
        SetForegroundPanelEnabled(true);

        // ミッションUIを無効化
        SetMissionUIEnabled(false);

        // ゲーム履歴を更新
        UpdateGameHistoryUI();

        // リザルトUIを有効化
        SetResultUIEnabled(true);

        // 状態アイコンを更新
        UpdateStatusIcon();
    }

    /// <summary>
    /// ゴール記事タイトル変更時の処理
    /// </summary>
    /// <param name="message">ゴール記事タイトル変更メッセージ</param>
    private void OnGoalArticleTitleChanged(
        GoalArticleTitleChangedMessage message)
    {
        UpdateGameSettingsUI();
        UpdateMissionUI();
    }

    /// <summary>
    /// 記事遷移完了時の処理
    /// </summary>
    /// <param name="message">記事遷移完了メッセージ</param>
    private void OnArticleNavigationCompleted(
        ArticleNavigationCompletedMessage message)
    {
        // 遷移回数を更新
        UpdateNavigationUI();

        // 記事履歴を更新
        UpdateArticleUI();

        // 状態アイコンを更新
        UpdateStatusIcon();
    }

    /// <summary>
    /// ゲーム設定情報を表示する
    /// </summary>
    private void UpdateGameSettingsUI()
    {
        if (_gameManager == null ||
            _goalArticleTitleText == null)
        {
            return;
        }

        // ゲームクリア時はメッセージを表示
        if (_gameManager.IsGameClear)
        {
            _goalArticleTitleText.SetText("おめでとう");
            return;
        }

        // ゲーム失敗時はメッセージを表示
        if (_gameManager.IsGameOver)
        {
            _goalArticleTitleText.SetText("残念");
            return;
        }

        // ゲーム開始前はスタート案内を表示
        if (!_gameManager.IsGameActive)
        {
            _goalArticleTitleText.SetText("左クリックで\nゲームスタート");
            return;
        }

        // ゴール記事タイトルを表示
        if (!string.IsNullOrWhiteSpace(_gameManager.GoalArticleTitle))
        {
            _goalArticleTitleText.SetText(
                _gameManager.GoalArticleTitle +
                "\nを目指そう");
        }
        else
        {
            _goalArticleTitleText.SetText(string.Empty);
        }
    }

    /// <summary>
    /// ミッション内容を表示する
    /// </summary>
    private void UpdateMissionUI()
    {
        if (_gameManager == null ||
            _missionText == null)
        {
            return;
        }

        // ゴール記事タイトルを取得
        string goalArticleTitle = _gameManager.GoalArticleTitle;

        // ミッション内容を設定
        if (string.IsNullOrWhiteSpace(goalArticleTitle))
        {
            _missionText.SetText(
                "\n\n" +
                "左クリックでページジャンプ\n" +
                "右クリックでもどる");
            return;
        }

        _missionText.SetText(
            $"{goalArticleTitle}を目指そう\n\n" +
            "左クリックでページジャンプ\n" +
            "右クリックでもどる");
    }

    /// <summary>
    /// 残り時間を表示する
    /// </summary>
    private void UpdateRemainingTimeUI()
    {
        if (_gameManager == null ||
            _remainingTimeText == null)
        {
            return;
        }

        // 残り時間を切り上げて取得
        int remainingSeconds =
            Mathf.CeilToInt(_gameManager.RemainingTime);

        // 表示する秒数に変更がなければ更新しない
        if (_previousRemainingSeconds == remainingSeconds)
        {
            return;
        }

        _previousRemainingSeconds = remainingSeconds;

        // 残り時間を表示
        _remainingTimeText.SetText(
            "残り時間\n{0:000}秒",
            remainingSeconds);
    }

    /// <summary>
    /// ページ遷移回数を表示する
    /// </summary>
    private void UpdateNavigationUI()
    {
        if (_webViewNavigationController == null ||
            _gameManager == null ||
            _navigationCountText == null)
        {
            return;
        }

        int navigationCount =
            _webViewNavigationController.NavigationCount;

        // 遷移回数に変更がなければ更新しない
        if (_previousNavigationCount == navigationCount)
        {
            return;
        }

        _previousNavigationCount = navigationCount;

        _navigationCountText.SetText(
            "遷移回数\n{0:00} / {1:00}",
            navigationCount,
            _gameManager.NavigationLimit);
    }

    /// <summary>
    /// 記事情報と遷移履歴を表示する
    /// </summary>
    private void UpdateArticleUI()
    {
        if (_webViewNavigationController == null)
        {
            return;
        }

        // 現在のルート履歴を取得
        string currentHistory =
            _webViewNavigationController.RecentHistoryText;

        // 履歴に変更がなければ処理しない
        if (_previousCurrentHistory == currentHistory)
        {
            return;
        }

        _previousCurrentHistory = currentHistory;

        // 最新5件のルート履歴を表示
        if (_currentHistoryText != null)
        {
            _currentHistoryText.SetText(currentHistory);
        }
    }

    /// <summary>
    /// ゲーム全体の遷移履歴を表示する
    /// </summary>
    private void UpdateGameHistoryUI()
    {
        if (_webViewNavigationController == null ||
            _gameHistoryText == null)
        {
            return;
        }

        // ゲーム履歴を表示
        _gameHistoryText.SetText(
            "記録\n" +
            _webViewNavigationController.GameHistoryText);
    }

    /// <summary>
    /// ゲーム状態に応じてアイコン画像を切り替える
    /// </summary>
    private void UpdateStatusIcon()
    {
        if (_gameManager == null ||
            _statusIconImage == null)
        {
            return;
        }

        StatusIconData targetIcon = GetStatusIcon();

        // アイコンに変更がなければ更新しない
        if (_previousStatusIcon == targetIcon.Icon)
        {
            return;
        }

        _previousStatusIcon = targetIcon.Icon;
        _statusIconImage.sprite = targetIcon.Icon;

        // Sprite本来のサイズに変更
        _statusIconImage.SetNativeSize();

        // 登録されたスケールを適用
        _statusIconImage.rectTransform.localScale =
            targetIcon.Scale;
    }

    /// <summary>
    /// 現在のゲーム状態に対応するアイコン設定を取得する
    /// </summary>
    private StatusIconData GetStatusIcon()
    {
        // ゲームクリア判定
        if (_gameManager.IsGameClear)
        {
            return _clearIcon;
        }

        // ゲームオーバー判定
        if (_gameManager.IsGameOver)
        {
            return _gameOverIcon;
        }

        // ピンチ状態判定
        if (_gameManager.IsPinch)
        {
            return _pinchIcon;
        }

        // 通常状態
        return _normalIcon;
    }

    /// <summary>
    /// 記事判定の完了結果を受け取る
    /// </summary>
    /// <param name="result">記事判定の成功状態</param>
    private void OnArticleValidationCompleted(bool result)
    {
        // ゲーム中以外は表示しない
        if (_gameManager == null ||
            !_gameManager.IsGameActive ||
            _gameManager.IsGameOver ||
            _gameManager.IsGameClear ||
            _articleValidationIconImage == null)
        {
            return;
        }

        // 判定結果に応じてスプライトを切り替え
        _articleValidationIconImage.sprite =
            result ? _successIcon : _failureIcon;

        // 新しい判定結果の表示位置を更新
        UpdateArticleValidationIconPosition();

        // 既存のフェード処理を停止
        if (_articleIconFadeCoroutine != null)
        {
            StopCoroutine(_articleIconFadeCoroutine);
        }

        // 不透明な状態からフェードを開始
        SetArticleIconAlpha(1f);

        _articleIconFadeCoroutine =
            StartCoroutine(FadeOutArticleValidationIcon());
    }

    /// <summary>
    /// 記事判定アイコンをマウス位置に追従させる
    /// </summary>
    private void UpdateArticleValidationIconPosition()
    {
        if (_articleValidationIconImage == null ||
            Mouse.current == null)
        {
            return;
        }

        // マウスカーソルの位置に移動
        _articleValidationIconImage.rectTransform.position =
            Mouse.current.position.ReadValue();
    }

    /// <summary>
    /// 記事判定アイコンをフェードアウトさせる
    /// </summary>
    private IEnumerator FadeOutArticleValidationIcon()
    {
        // 表示維持時間だけ不透明な状態を維持
        yield return new WaitForSecondsRealtime(
            ARTICLE_ICON_DISPLAY_DURATION);

        float elapsedTime = 0f;

        // 指定時間をかけて透明にする
        while (elapsedTime < ARTICLE_ICON_FADE_DURATION)
        {
            elapsedTime += Time.unscaledDeltaTime;

            float alpha = Mathf.Lerp(
                1f,
                0f,
                elapsedTime / ARTICLE_ICON_FADE_DURATION);

            SetArticleIconAlpha(alpha);

            yield return null;
        }

        // 完全に透明にする
        SetArticleIconAlpha(0f);

        _articleIconFadeCoroutine = null;
    }

    /// <summary>
    /// 記事判定アイコンのアルファ値を設定する
    /// </summary>
    /// <param name="alpha">設定するアルファ値</param>
    private void SetArticleIconAlpha(float alpha)
    {
        if (_articleValidationIconImage == null)
        {
            return;
        }

        Color color = _articleValidationIconImage.color;
        color.a = alpha;
        _articleValidationIconImage.color = color;
    }

    /// <summary>
    /// フォアグラウンドパネルの有効状態を切り替える
    /// </summary>
    /// <param name="enabled">有効状態</param>
    private void SetForegroundPanelEnabled(bool enabled)
    {
        if (_foregroundPanel != null)
        {
            _foregroundPanel.enabled = enabled;
        }
    }

    /// <summary>
    /// ミッションUIの有効状態を切り替える
    /// </summary>
    /// <param name="enabled">有効状態</param>
    private void SetMissionUIEnabled(bool enabled)
    {
        if (_missionText != null)
        {
            _missionText.enabled = enabled;
        }
    }

    /// <summary>
    /// リザルトUIの有効状態を切り替える
    /// </summary>
    /// <param name="enabled">有効状態</param>
    private void SetResultUIEnabled(bool enabled)
    {
        if (_gameHistoryText != null)
        {
            _gameHistoryText.enabled = enabled;
        }
    }
}