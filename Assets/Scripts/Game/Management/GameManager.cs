// ======================================================
// GameManager.cs
// 作成者   : 高橋一翔
// 作成日時 : 2026-11-27
// 更新日時 : 2026-12-17
// ======================================================

using Cysharp.Threading.Tasks;
using System;
using UniRx;
using UnityEngine;
using static GoalUrlProvider;

/// <summary>
/// ゲーム全体の進行状態を管理する
/// </summary>
public class GameManager : MonoBehaviour
{
    [Header("ゲーム設定")]

    /// <summary>
    /// ゲームの制限時間（秒）
    /// </summary>
    [Tooltip("ゲームの制限時間（秒）")]
    [SerializeField]
    private float _timeLimit = 300f;

    /// <summary>
    /// ゲーム中に許可されるページ遷移回数
    /// </summary>
    [Tooltip("ゲーム中に許可されるページ遷移回数")]
    [SerializeField]
    private int _navigationLimit = 100;

    [Header("コンポーネント設定")]

    /// <summary>
    /// ゴールURLの決定を管理するクラス
    /// </summary>
    [Tooltip("ゴールURLの決定を管理するクラス")]
    [SerializeField]
    private GoalUrlProvider _goalUrlProvider;

    /// <summary>
    /// WikipediaのWebViewと記事遷移を管理するコントローラー
    /// </summary>
    [Tooltip("WikipediaのWebViewと記事遷移を管理するコントローラー")]
    [SerializeField]
    private WikipediaWebViewNavigationController
        _webViewNavigationController;

    /// <summary>
    /// WebViewの入力管理クラス
    /// </summary>
    [Tooltip("WebViewの入力管理クラス")]
    [SerializeField]
    private WikipediaWebViewInputHandler _webViewInputHandler;

    /// <summary>
    /// 前景パネルの入力管理クラス
    /// </summary>
    [Tooltip("前景パネルの入力管理クラス")]
    [SerializeField]
    private ForegroundPanelInputHandler _foregroundPanelInputHandler;

    /// <summary>
    /// ゴール選択UIの入力管理クラス
    /// </summary>
    [Tooltip("ゴール選択UIの入力管理クラス")]
    [SerializeField]
    private GoalSelectionUIHandler _goalSelectionUIHandler;

    /// <summary>
    /// ゴール記事のURL
    /// </summary>
    private string _goalArticleUrl;

    /// <summary>
    /// ゴール記事のタイトル
    /// </summary>
    private string _goalArticleTitle;

    /// <summary>
    /// 残り時間
    /// </summary>
    private float _remainingTime;

    /// <summary>
    /// 前回確認したページ遷移回数
    /// </summary>
    private int _previousNavigationCount = -1;

    /// <summary>
    /// ゲームの進行状態
    /// </summary>
    private bool _isGameActive;

    /// <summary>
    /// ゲームの終了状態
    /// </summary>
    private bool _isGameOver;

    /// <summary>
    /// ゲームクリア状態
    /// </summary>
    private bool _isGameClear;

    /// <summary>
    /// ゴール記事の取得が完了しているか
    /// </summary>
    private bool _isGoalArticleReady;

    /// <summary>
    /// ゴール記事を検証中か
    /// </summary>
    private bool _isValidatingGoal;

    /// <summary>
    /// 初回記事遷移が完了したかどうか
    /// </summary>
    private bool _isInitialNavigationCompleted;

    /// <summary>
    /// ゲームを一度でも開始したか
    /// </summary>
    private bool _hasGameStarted;

    /// <summary>
    /// ゴール記事を再抽選・変更中か
    /// </summary>
    private bool _isRerolling;

    /// <summary>
    /// ゴール記事のタイトル
    /// </summary>
    public string GoalArticleTitle => _goalArticleTitle;

    /// <summary>
    /// ゲーム中に許可されるページ遷移回数
    /// </summary>
    public int NavigationLimit => _navigationLimit;

    /// <summary>
    /// 残り時間
    /// </summary>
    public float RemainingTime => _remainingTime;

    /// <summary>
    /// ゲームの進行状態
    /// </summary>
    public bool IsGameActive => _isGameActive;

    /// <summary>
    /// ゲームの終了状態
    /// </summary>
    public bool IsGameOver => _isGameOver;

    /// <summary>
    /// ゲームクリア状態
    /// </summary>
    public bool IsGameClear => _isGameClear;

    /// <summary>
    /// ピンチ状態かどうか
    /// </summary>
    public bool IsPinch
    {
        get
        {
            if (!_isGameActive ||
                _webViewNavigationController == null)
            {
                return false;
            }

            // 残り遷移可能回数を取得
            int remainingNavigationCount =
                _navigationLimit -
                _webViewNavigationController.NavigationCount;

            // ピンチ状態を判定
            return _remainingTime <= PINCH_REMAINING_TIME ||
                   remainingNavigationCount <
                   PINCH_REMAINING_NAVIGATION_COUNT;
        }
    }

    /// <summary>
    /// ピンチ状態と判定する残り時間
    /// </summary>
    private const float PINCH_REMAINING_TIME = 60f;

    /// <summary>
    /// ピンチ状態と判定する残り遷移可能回数
    /// </summary>
    private const int PINCH_REMAINING_NAVIGATION_COUNT = 20;

    /// <summary>
    /// 初期化処理
    /// </summary>
    private void Awake()
    {
        // 制限時間を確認
        if (float.IsNaN(_timeLimit) ||
            float.IsInfinity(_timeLimit) ||
            _timeLimit <= 0f)
        {
            Debug.LogError(
                "制限時間には0より大きい有限値を設定してください。",
                this);

            enabled = false;
            return;
        }

        // ページ遷移回数の上限を確認
        if (_navigationLimit <= 0)
        {
            Debug.LogError(
                "ページ遷移回数の上限は0より大きい値を設定してください。",
                this);

            enabled = false;
            return;
        }

        // ゴールURLプロバイダーを確認
        if (_goalUrlProvider == null)
        {
            Debug.LogError(
                "GoalUrlProviderが設定されていません。",
                this);

            enabled = false;
            return;
        }

        // WebViewコントローラーを確認
        if (_webViewNavigationController == null)
        {
            Debug.LogError(
                "WikipediaWebViewNavigationControllerが設定されていません。",
                this);

            enabled = false;
            return;
        }

        // 残り時間を初期化
        _remainingTime = _timeLimit;

        // 記事遷移イベントを購読
        _webViewNavigationController.ArticleNavigated +=
            OnArticleNavigated;

        if (_foregroundPanelInputHandler != null)
        {
            // 前景パネルのクリックイベントを購読
            _foregroundPanelInputHandler.OnForegroundPanelClicked +=
                OnForegroundPanelClicked;

            // ゴール再抽選イベントを購読
            _foregroundPanelInputHandler.OnRerollRequested +=
                OnRerollRequested;
        }

        if (_goalSelectionUIHandler != null)
        {
            // ゴール選択UIの選択を購読
            _goalSelectionUIHandler.OnGoalSelected
                .Subscribe(OnGoalSelected)
                .AddTo(this);

            // 初回のゴール記事を取得するまでは選択できないようにする
            _goalSelectionUIHandler.SetInteractable(false);
        }
    }

    /// <summary>
    /// 開始処理
    /// </summary>
    private void Start()
    {
        // ゴール記事の取得を開始
        // URL直接指定では同じフレーム内で取得が終わるため、他のクラスがAwakeで通知を購読し終えてから始める
        InitializeGoalArticleAsync().Forget();
    }

    /// <summary>
    /// 毎フレームの更新処理
    /// </summary>
    private void Update()
    {
        if (!_isGameActive || !_isInitialNavigationCompleted)
        {
            return;
        }

        // 残り時間を更新
        _remainingTime -= Time.deltaTime;

        if (_remainingTime <= 0f)
        {
            _remainingTime = 0f;
            EndGame();
            return;
        }

        // ページ遷移可能状態を更新
        UpdateNavigationState();
    }

    /// <summary>
    /// オブジェクト破棄時にイベント購読を解除する
    /// </summary>
    private void OnDestroy()
    {
        if (_webViewNavigationController != null)
        {
            _webViewNavigationController.ArticleNavigated -=
                OnArticleNavigated;
        }

        if (_foregroundPanelInputHandler != null)
        {
            _foregroundPanelInputHandler.OnForegroundPanelClicked -=
                OnForegroundPanelClicked;

            _foregroundPanelInputHandler.OnRerollRequested -=
                OnRerollRequested;

            _foregroundPanelInputHandler.StopInput();
        }
    }

    /// <summary>
    /// ゴール記事を非同期で初期化する
    /// </summary>
    private async UniTaskVoid InitializeGoalArticleAsync()
    {
        try
        {
            // ゴール記事を非同期で取得
            GoalArticleData goalArticle =
                await _goalUrlProvider.GetGoalArticleAsync(
                    this.GetCancellationTokenOnDestroy());

            // 算出完了状態を確認
            if (!_goalUrlProvider.IsReady)
            {
                throw new InvalidOperationException(
                    "ゴール記事の算出が完了していません。");
            }

            // 取得したゴール記事を反映
            ApplyGoalArticle(goalArticle);

            // ゴール記事の取得完了
            _isGoalArticleReady = true;

            // 前景パネルの入力を開始
            _foregroundPanelInputHandler?.StartInput();

            // ゴール選択UIを操作できるようにする
            _goalSelectionUIHandler?.SetInteractable(true);
        }
        catch (OperationCanceledException)
        {
            // オブジェクト破棄時のキャンセルは無視
        }
        catch (Exception exception)
        {
            Debug.LogError(
                $"ゴール記事の初期化に失敗しました。\n{exception}",
                this);
        }
    }

    /// <summary>
    /// ゴール選択を変更できる状態か判定する
    /// </summary>
    /// <returns>変更可能な場合はtrue</returns>
    private bool CanChangeGoalSelection()
    {
        return _isGoalArticleReady &&
               !_hasGameStarted &&
               !_isGameActive &&
               !_isGameOver &&
               !_isGameClear &&
               !_isRerolling &&
               !_isValidatingGoal &&
               _goalUrlProvider != null &&
               !_goalUrlProvider.IsCalculating;
    }

    /// <summary>
    /// ゴール選択UIでゴールが選択されたときの処理
    /// </summary>
    /// <param name="option">選択されたゴールの選択肢</param>
    private void OnGoalSelected(GoalSelectionOption option)
    {
        if (!CanChangeGoalSelection())
        {
            // 変更できない場合はUIの表示を現在の選択状態に戻す
            _goalSelectionUIHandler.SyncSelection();
            return;
        }

        // 選択肢の決定方法に応じて選択
        bool isSelected;

        if (option.Mode == GoalSelectionMode.DirectUrl)
        {
            isSelected =
                _goalUrlProvider.TrySelectDirectUrl(option.Index);
        }
        else
        {
            isSelected =
                _goalUrlProvider.TrySelectCategory(option.Index);
        }

        // 選択できなければUIの表示を現在の選択状態に戻す
        if (!isSelected)
        {
            _goalSelectionUIHandler.SyncSelection();
            return;
        }

        // 選択したゴール記事を取得
        ChangeGoalSelectionAsync().Forget();
    }

    /// <summary>
    /// 選択されたゴール記事を再取得する
    /// </summary>
    private async UniTaskVoid ChangeGoalSelectionAsync()
    {
        // 多重実行やゲーム開始後の処理を防止
        if (_isRerolling ||
            _isValidatingGoal ||
            _hasGameStarted)
        {
            return;
        }

        _isRerolling = true;

        // 取得中はゴール選択UIを操作できないようにする
        _goalSelectionUIHandler?.SetInteractable(false);

        try
        {
            // 選択された設定からゴール記事を取得
            GoalArticleData goalArticle =
                await _goalUrlProvider.GetGoalArticleAsync(
                    this.GetCancellationTokenOnDestroy());

            // ゲーム開始前であることを再確認
            if (_hasGameStarted)
            {
                return;
            }

            // 選択したゴール記事を反映
            ApplyGoalArticle(goalArticle);
        }
        catch (OperationCanceledException)
        {
            // オブジェクト破棄時のキャンセルは無視
        }
        catch (Exception exception)
        {
            Debug.LogWarning(
                $"ゴール記事の変更に失敗しました。\n{exception.Message}",
                this);
        }
        finally
        {
            _isRerolling = false;

            // ゲーム開始前であればゴール選択UIを再び操作できるようにする
            if (!_hasGameStarted)
            {
                _goalSelectionUIHandler?.SetInteractable(true);
            }
        }
    }

    /// <summary>
    /// ゲームを開始する
    /// </summary>
    private void StartGame()
    {
        // ゴール記事の取得が完了していない場合は開始しない
        if (!_isGoalArticleReady ||
            _isRerolling ||
            _isValidatingGoal)
        {
            return;
        }

        // ゴール記事の検証を開始
        ValidateGoalAndStartGameAsync().Forget();
    }

    /// <summary>
    /// ゴール記事を検証してゲームを開始する
    /// </summary>
    private async UniTask ValidateGoalAndStartGameAsync()
    {
        // 重複実行を防止
        if (_isValidatingGoal)
        {
            return;
        }

        _isValidatingGoal = true;

        // 検証中はゴール選択UIを操作できないようにする
        _goalSelectionUIHandler?.SetInteractable(false);

        try
        {
            // ゴール記事のURL形式・名前空間を検証し、APIで正式な情報を取得
            GoalArticleData? canonicalArticle =
                await WikipediaArticleValidator.ResolveCanonicalArticleAsync(
                    _goalArticleUrl,
                    this.GetCancellationTokenOnDestroy());

            if (!canonicalArticle.HasValue)
            {
                Debug.LogWarning(
                    $"ゴール記事の検証に失敗しました: {_goalArticleUrl}",
                    this);

                return;
            }

            // 正式な記事情報を取得
            GoalArticleData articleData = canonicalArticle.Value;

            // カテゴリの記事一覧のタイトルが正式なタイトルと異なれば差し替える
            _goalUrlProvider.ApplyCanonicalGoalArticle(articleData);

            // 正式なゴール記事情報を反映
            ApplyGoalArticle(articleData);

            // ゲーム状態を初期化
            _remainingTime = _timeLimit;
            _isGameOver = false;
            _isGameClear = false;
            _isGameActive = true;
            _isInitialNavigationCompleted = false;

            // ゲーム開始済み状態を更新
            _hasGameStarted = true;

            _previousNavigationCount = -1;

            // ゲーム開始イベントを発行
            MessageBroker.Default.Publish(
                new GameStartedMessage());

            // 記事遷移を許可する
            _webViewNavigationController.SetCanNavigate(true);

            // 前景パネルの入力を停止
            // 長押しでのシーン再読み込みを両方の入力クラスで同時に受け付けないよう、ゲーム中はWebView側だけにする
            if (_foregroundPanelInputHandler != null)
            {
                _foregroundPanelInputHandler.StopInput();
            }

            // WebViewの入力を有効化
            _webViewInputHandler?.StartInput();

            // スタート記事（初期ページ）を読み込む
            _webViewNavigationController.LoadInitialPage();
        }
        catch (OperationCanceledException)
        {
            // オブジェクト破棄時のキャンセルは無視
        }
        catch (Exception exception)
        {
            Debug.LogException(exception, this);
        }
        finally
        {
            _isValidatingGoal = false;

            // 検証に失敗してゲームが始まらなかった場合は再び選択できるようにする
            if (!_hasGameStarted)
            {
                _goalSelectionUIHandler?.SetInteractable(true);
            }
        }
    }

    /// <summary>
    /// ゲームを終了する
    /// </summary>
    /// <param name="isClear">ゲームクリア状態</param>
    private void EndGame(bool isClear = false)
    {
        if (!_isGameActive)
        {
            return;
        }

        _isGameActive = false;
        _isGameOver = true;
        _isGameClear = isClear;

        // 記事遷移を禁止する
        _webViewNavigationController?.SetCanNavigate(false);

        // WebViewの入力を無効化
        _webViewInputHandler?.StopInput();

        // 前景パネルの入力を再開
        if (_foregroundPanelInputHandler != null)
        {
            _foregroundPanelInputHandler.StartInput();
        }

        // ゲーム終了イベントを発行
        MessageBroker.Default.Publish(
            new GameEndedMessage(isClear));
    }

    /// <summary>
    /// ゴール記事情報を更新する
    /// </summary>
    /// <param name="articleData">更新するゴール記事情報</param>
    private void ApplyGoalArticle(GoalArticleData articleData)
    {
        // ゴール記事のURLを更新
        _goalArticleUrl = articleData.Url;

        // ゴール記事のタイトルを設定して通知
        SetGoalArticleTitle(articleData.Title);
    }

    /// <summary>
    /// ゴール記事のタイトルを設定して通知する
    /// </summary>
    /// <param name="title">ゴール記事のタイトル</param>
    private void SetGoalArticleTitle(string title)
    {
        // ゴール記事のタイトルを更新
        _goalArticleTitle = title;

        // ゴール記事のタイトル変更イベントを発行
        MessageBroker.Default.Publish(
            new GoalArticleTitleChangedMessage(_goalArticleTitle));
    }

    /// <summary>
    /// 記事遷移完了時の処理
    /// </summary>
    /// <param name="url">遷移先URL</param>
    private void OnArticleNavigated(string url)
    {
        if (!_isGameActive)
        {
            return;
        }

        // 記事遷移完了イベントを発行
        MessageBroker.Default.Publish(
            new ArticleNavigationCompletedMessage(url));

        // 初回遷移完了時はタイマーを開始
        if (!_isInitialNavigationCompleted)
        {
            _isInitialNavigationCompleted = true;
        }

        // 遷移先URLから記事タイトルを取得
        // URLのタイトルは空白が「_」になっているため、ゴール記事（APIの正式名）と同じ空白区切りに揃える
        if (!WikipediaArticleValidator.TryValidateArticleUrl(
            url,
            out GoalArticleData articleData))
        {
            return;
        }

        // ゴール記事への到達を判定
        if (articleData.Title == _goalArticleTitle)
        {
            EndGame(true);
        }
    }

    /// <summary>
    /// 前景パネルがクリックされたときの処理
    /// </summary>
    private void OnForegroundPanelClicked()
    {
        // ゲーム開始前以外は無視
        if (!_isGoalArticleReady ||
            _isGameActive ||
            _isGameOver ||
            _isGameClear ||
            _isRerolling)
        {
            return;
        }

        // ゴール選択UIの操作によるクリックではゲームを開始しない
        if (_goalSelectionUIHandler != null &&
            _goalSelectionUIHandler.IsPointerOverSelectionUI())
        {
            return;
        }

        // ゲームを開始
        StartGame();
    }

    /// <summary>
    /// ゴール記事の再抽選要求を受け取ったときの処理
    /// </summary>
    private void OnRerollRequested()
    {
        // ゲーム開始前以外や処理中の場合は無視
        if (_hasGameStarted ||
            _isGameActive ||
            _isGameOver ||
            _isGameClear ||
            _isRerolling ||
            _isValidatingGoal)
        {
            return;
        }

        // 初回ゴール記事の取得中や失敗時は実行しない
        if (!_isGoalArticleReady ||
            _goalUrlProvider == null ||
            _goalUrlProvider.IsCalculating)
        {
            return;
        }

        // URL直接指定モードでは再抽選しない
        if (_goalUrlProvider.SelectionMode !=
            GoalUrlProvider.GoalSelectionMode.Category)
        {
            return;
        }

        // 再抽選処理を開始
        RerollGoalArticleAsync().Forget();
    }

    /// <summary>
    /// ゴール記事を再抽選する
    /// </summary>
    private async UniTaskVoid RerollGoalArticleAsync()
    {
        // 多重実行やゲーム開始後の処理を防止
        if (_isRerolling ||
            _isValidatingGoal ||
            _hasGameStarted)
        {
            return;
        }

        _isRerolling = true;

        // 再抽選中はゴール選択UIを操作できないようにする
        _goalSelectionUIHandler?.SetInteractable(false);

        try
        {
            // カテゴリの記事一覧からゴール記事を再抽選
            GoalArticleData goalArticle =
                await _goalUrlProvider.RerollGoalArticleAsync(
                    this.GetCancellationTokenOnDestroy());

            // ゲーム開始前であることを再確認
            if (_hasGameStarted)
            {
                return;
            }

            // 再抽選したゴール記事を反映
            ApplyGoalArticle(goalArticle);
        }
        catch (OperationCanceledException)
        {
            // オブジェクト破棄時のキャンセルは無視
        }
        catch (Exception exception)
        {
            Debug.LogWarning(
                $"ゴール記事の再抽選に失敗しました。\n{exception.Message}",
                this);
        }
        finally
        {
            _isRerolling = false;

            // ゲーム開始前であればゴール選択UIを再び操作できるようにする
            if (!_hasGameStarted)
            {
                _goalSelectionUIHandler?.SetInteractable(true);
            }
        }
    }

    /// <summary>
    /// ページ遷移可能状態を更新する
    /// </summary>
    private void UpdateNavigationState()
    {
        if (_webViewNavigationController == null)
        {
            return;
        }

        int navigationCount =
            _webViewNavigationController.NavigationCount;

        // 遷移回数に変更がなければ処理しない
        if (navigationCount == _previousNavigationCount)
        {
            return;
        }

        _previousNavigationCount = navigationCount;

        // 遷移回数上限に到達した場合はゲームオーバー
        if (navigationCount >= _navigationLimit)
        {
            EndGame();
            return;
        }

        // ゲーム進行状態と遷移回数から遷移可否を決定
        bool canNavigate =
            _isGameActive &&
            navigationCount < _navigationLimit;

        _webViewNavigationController.SetCanNavigate(
            canNavigate);
    }
}