// ======================================================
// GoalSelectionUIHandler.cs
// 作成者   : 高橋一翔
// 作成日時 : 2026-12-15
// 更新日時 : 2026-12-15
// ======================================================

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;
using UniRx;

/// <summary>
/// ゴール記事の決定方法をドロップダウンで選択させる
/// </summary>
internal class GoalSelectionUIHandler : MonoBehaviour
{
    /// <summary>
    /// ゴールの選択に使用するドロップダウン
    /// </summary>
    [Header("UI設定")]
    [Tooltip("ゴールの選択に使用するドロップダウン")]
    [SerializeField]
    private TMP_Dropdown _dropdown;

    /// <summary>
    /// 選択肢の取得元
    /// </summary>
    [Header("コンポーネント設定")]
    [Tooltip("選択肢の取得元となるGoalUrlProvider")]
    [SerializeField]
    private GoalUrlProvider _goalUrlProvider;

    /// <summary>
    /// ドロップダウンの並び順に対応した選択肢一覧
    /// </summary>
    private readonly List<GoalSelectionOption> _options =
        new List<GoalSelectionOption>();

    /// <summary>
    /// ゴールが選択されたときの通知
    /// </summary>
    private readonly Subject<GoalSelectionOption> _goalSelectedSubject =
        new Subject<GoalSelectionOption>();

    /// <summary>
    /// 現在のゴール記事のタイトル
    /// </summary>
    private string _goalArticleTitle;

    /// <summary>
    /// ドロップダウンのRectTransform
    /// </summary>
    private RectTransform _dropdownRect;

    /// <summary>
    /// ドロップダウンを描画するCanvasのカメラ
    /// </summary>
    private Camera _eventCamera;

    /// <summary>
    /// カテゴリの選択肢に付ける接頭辞
    /// </summary>
    private const string CATEGORY_LABEL_PREFIX = "カテゴリ: ";

    /// <summary>
    /// ゴールが選択されたときの通知
    /// </summary>
    public IObservable<GoalSelectionOption> OnGoalSelected =>
        _goalSelectedSubject;

    /// <summary>
    /// 初期化処理
    /// </summary>
    private void Awake()
    {
        // ドロップダウンを確認
        if (_dropdown == null)
        {
            Debug.LogError(
                "TMP_Dropdownが設定されていません。",
                this);

            enabled = false;
            return;
        }

        // GoalUrlProviderを確認
        if (_goalUrlProvider == null)
        {
            Debug.LogError(
                "GoalUrlProviderが設定されていません。",
                this);

            enabled = false;
            return;
        }

        _dropdownRect = _dropdown.transform as RectTransform;

        // Screen Space - Overlay のCanvasではカメラを使わずに座標判定する
        Canvas canvas = _dropdown.GetComponentInParent<Canvas>();

        if (canvas != null &&
            canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
        {
            _eventCamera = canvas.rootCanvas.worldCamera;
        }

        // 選択肢を作成
        BuildOptions();

        // 選択変更を購読
        _dropdown.onValueChanged.AddListener(OnDropdownValueChanged);

        // ゴール記事が決まったら表示を記事タイトルに合わせる
        MessageBroker.Default
            .Receive<GoalArticleTitleChangedMessage>()
            .Subscribe(OnGoalArticleTitleChanged)
            .AddTo(this);

        // ゲーム開始後はゴールを変更できないため、選択UIを非表示にする
        MessageBroker.Default
            .Receive<GameStartedMessage>()
            .Subscribe(_ => Hide())
            .AddTo(this);
    }

    /// <summary>
    /// オブジェクト破棄時に購読を解除する
    /// </summary>
    private void OnDestroy()
    {
        if (_dropdown != null)
        {
            _dropdown.onValueChanged.RemoveListener(OnDropdownValueChanged);
        }

        _goalSelectedSubject.OnCompleted();
        _goalSelectedSubject.Dispose();
    }

    /// <summary>
    /// GoalUrlProviderの設定からドロップダウンの選択肢を作成する
    /// </summary>
    private void BuildOptions()
    {
        _options.Clear();

        // URL直接指定の選択肢を追加
        IReadOnlyList<string> goalUrls = _goalUrlProvider.GoalUrls;

        if (goalUrls != null)
        {
            for (int i = 0; i < goalUrls.Count; i++)
            {
                _options.Add(
                    new GoalSelectionOption(
                        GoalUrlProvider.GoalSelectionMode.DirectUrl,
                        i,
                        GetDirectUrlLabel(goalUrls[i])));
            }
        }

        // カテゴリ指定の選択肢を追加
        IReadOnlyList<WikipediaCategorySettings> categorySettings =
            _goalUrlProvider.CategorySettings;

        if (categorySettings != null)
        {
            for (int i = 0; i < categorySettings.Count; i++)
            {
                // カテゴリ名が空、または記事一覧が未収集の設定は選択できないため除外する
                if (categorySettings[i] == null ||
                    string.IsNullOrWhiteSpace(
                        categorySettings[i].CategoryName) ||
                    !categorySettings[i].HasArticles)
                {
                    continue;
                }

                _options.Add(
                    new GoalSelectionOption(
                        GoalUrlProvider.GoalSelectionMode.Category,
                        i,
                        CATEGORY_LABEL_PREFIX +
                        categorySettings[i].CategoryName));
            }
        }

        // ドロップダウンに表示名を設定
        List<string> labels = new List<string>(_options.Count);

        foreach (GoalSelectionOption option in _options)
        {
            labels.Add(option.Label);
        }

        _dropdown.ClearOptions();
        _dropdown.AddOptions(labels);

        // 現在の選択状態を反映
        SyncSelection();
    }

    /// <summary>
    /// 直接指定URLの表示名を取得する
    /// </summary>
    /// <param name="url">ゴール記事のURL</param>
    /// <returns>記事タイトル。取得できない場合はURL</returns>
    private string GetDirectUrlLabel(string url)
    {
        if (WikipediaUrlUtility.TryGetArticleTitle(
            url,
            out string articleTitle))
        {
            // URL上のタイトルは空白が「_」になっているため、表示用に空白へ戻す
            return articleTitle.Replace('_', ' ');
        }

        return url;
    }

    /// <summary>
    /// GoalUrlProviderの選択状態をドロップダウンに反映する
    /// </summary>
    public void SyncSelection()
    {
        if (_dropdown == null ||
            _goalUrlProvider == null)
        {
            return;
        }

        // 現在の決定方法に対応するインデックスを取得
        int selectedIndex =
            _goalUrlProvider.SelectionMode ==
            GoalUrlProvider.GoalSelectionMode.DirectUrl
                ? _goalUrlProvider.SelectedUrlIndex
                : _goalUrlProvider.SelectedCategoryIndex;

        for (int i = 0; i < _options.Count; i++)
        {
            if (_options[i].Mode != _goalUrlProvider.SelectionMode ||
                _options[i].Index != selectedIndex)
            {
                continue;
            }

            // 選択通知を出さずに表示だけを合わせる
            _dropdown.SetValueWithoutNotify(i);
            break;
        }

        // 選択肢名で上書きされた表示を、決定済みのゴール記事タイトルに戻す
        ShowGoalArticleTitle();
    }

    /// <summary>
    /// ゴール記事のタイトルが変更されたときの処理
    /// </summary>
    /// <param name="message">ゴール記事タイトル変更メッセージ</param>
    private void OnGoalArticleTitleChanged(
        GoalArticleTitleChangedMessage message)
    {
        _goalArticleTitle = message.Title;

        ShowGoalArticleTitle();
    }

    /// <summary>
    /// ドロップダウンの表示欄にゴール記事のタイトルを表示する
    /// </summary>
    private void ShowGoalArticleTitle()
    {
        // カテゴリ選択時は抽選された記事名を見せたいため、選択肢名ではなく記事タイトルを表示する
        if (_dropdown == null ||
            _dropdown.captionText == null ||
            string.IsNullOrWhiteSpace(_goalArticleTitle))
        {
            return;
        }

        _dropdown.captionText.SetText(_goalArticleTitle);
    }

    /// <summary>
    /// ドロップダウンの操作可否を切り替える
    /// </summary>
    /// <param name="isInteractable">操作できるようにするか</param>
    public void SetInteractable(bool isInteractable)
    {
        if (_dropdown == null)
        {
            return;
        }

        _dropdown.interactable = isInteractable;
    }

    /// <summary>
    /// マウスカーソルが選択UIの上にあるか判定する
    /// </summary>
    /// <returns>選択UIの上にある、または一覧を開いている場合はtrue</returns>
    public bool IsPointerOverSelectionUI()
    {
        if (_dropdown == null ||
            !_dropdown.isActiveAndEnabled)
        {
            return false;
        }

        // 一覧を開いている間のクリックは項目の選択か一覧を閉じる操作になる
        if (_dropdown.IsExpanded)
        {
            return true;
        }

        if (Mouse.current == null)
        {
            return false;
        }

        return RectTransformUtility.RectangleContainsScreenPoint(
            _dropdownRect,
            Mouse.current.position.ReadValue(),
            _eventCamera);
    }

    /// <summary>
    /// ドロップダウンの選択が変更されたときの処理
    /// </summary>
    /// <param name="value">選択されたドロップダウンのインデックス</param>
    private void OnDropdownValueChanged(int value)
    {
        if (value < 0 ||
            value >= _options.Count)
        {
            return;
        }

        // 選択されたゴールを通知
        _goalSelectedSubject.OnNext(_options[value]);
    }

    /// <summary>
    /// 選択UIを非表示にする
    /// </summary>
    private void Hide()
    {
        // 開いている一覧を閉じる
        if (_dropdown != null)
        {
            _dropdown.Hide();
        }

        // ドロップダウンと「を目指そう」のテキストをまとめて隠すため、このコンポーネントを付けた親ごと非表示にする
        gameObject.SetActive(false);
    }
}