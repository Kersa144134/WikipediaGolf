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
using UnityEngine.UI;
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
    /// 記事名が長いときに広げるドロップダウンの最大幅
    /// </summary>
    [Header("サイズ設定")]
    [Tooltip("記事名が長いときに広げるドロップダウンの最大幅")]
    [SerializeField, Min(0f)]
    private float _maxWidth = 1000f;

    /// <summary>
    /// 2行で表示するときの最小の文字サイズ
    /// </summary>
    [Tooltip("最大幅でも1行に収まらず2行で表示するとき、縮める文字サイズの下限")]
    [SerializeField, Min(1f)]
    private float _wrappedMinFontSize = 20f;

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
    /// ドロップダウンの大きさを決めるLayoutElement
    /// </summary>
    private LayoutElement _dropdownLayout;

    /// <summary>
    /// ドロップダウンの通常の幅
    /// </summary>
    private float _defaultWidth;

    /// <summary>
    /// ドロップダウンの通常の高さ
    /// </summary>
    private float _defaultHeight;

    /// <summary>
    /// 表示欄の文字サイズを自動調整する設定か
    /// </summary>
    private bool _isDefaultAutoSizing;

    /// <summary>
    /// カテゴリの選択肢に付ける接頭辞
    /// </summary>
    private const string CATEGORY_LABEL_PREFIX = "カテゴリ: ";

    /// <summary>
    /// 2行分の表示の高さを測るための文字列
    /// </summary>
    private const string TWO_LINE_SAMPLE_TEXT = "あ\nあ";

    /// <summary>
    /// 2行で表示するときに文字サイズを縮める間隔
    /// </summary>
    private const float WRAPPED_FONT_SIZE_STEP = 1f;

    /// <summary>
    /// 2行に収まったかを判定するときの高さの誤差の許容値
    /// </summary>
    private const float LINE_HEIGHT_TOLERANCE = 1f;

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

        // 記事名に合わせて大きさを変えるため、通常の大きさを記録する
        _dropdownLayout = _dropdown.GetComponent<LayoutElement>();

        if (_dropdownLayout != null)
        {
            _defaultWidth = _dropdownLayout.preferredWidth;
            _defaultHeight = _dropdownLayout.preferredHeight;
        }

        if (_dropdown.captionText != null)
        {
            _isDefaultAutoSizing = _dropdown.captionText.enableAutoSizing;
        }
        else
        {
            Debug.LogWarning(
                "LayoutElementが設定されていないため、記事名に合わせてドロップダウンの大きさを変えません。",
                this);
        }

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

        // 記事名が入りきるように大きさを合わせる
        FitToGoalArticleTitle();
    }

    /// <summary>
    /// ゴール記事のタイトルが入りきるようにドロップダウンの幅と行数を変える
    /// </summary>
    private void FitToGoalArticleTitle()
    {
        if (_dropdownLayout == null)
        {
            return;
        }

        TMP_Text caption = _dropdown.captionText;

        // 前回2行で表示したときに固定した文字サイズを、1行表示の設定に戻す
        caption.enableAutoSizing = _isDefaultAutoSizing;
        caption.textWrappingMode = TextWrappingModes.NoWrap;

        // 文字サイズを自動調整する場合、推奨幅は最大の文字サイズで計算される
        float maxFontSize =
            caption.enableAutoSizing
                ? caption.fontSizeMax
                : caption.fontSize;

        float minFontSize =
            caption.enableAutoSizing
                ? caption.fontSizeMin
                : caption.fontSize;

        // 表示欄の上下左右の余白
        float horizontalPadding =
            _dropdownRect.rect.width -
            caption.rectTransform.rect.width;

        float verticalPadding =
            _dropdownRect.rect.height -
            caption.rectTransform.rect.height;

        // 1行で表示したときに必要な幅
        float textWidth =
            caption.GetPreferredValues(
                _goalArticleTitle,
                Mathf.Infinity,
                Mathf.Infinity).x;

        float requiredWidth = textWidth + horizontalPadding;
        float requiredMinWidth =
            textWidth * minFontSize / maxFontSize + horizontalPadding;

        // 最大幅で文字を最小まで縮めても1行に収まらなければ、折り返して2行で表示する
        if (requiredMinWidth > _maxWidth)
        {
            float captionHeight =
                FitWrappedFontSize(
                    caption,
                    _maxWidth - horizontalPadding,
                    maxFontSize);

            _dropdownLayout.preferredWidth = _maxWidth;
            _dropdownLayout.preferredHeight = Mathf.Max(
                captionHeight + verticalPadding,
                _defaultHeight);

            return;
        }

        // 通常の幅に収まらなければ最大幅まで広げ、それでもはみ出す分は文字サイズの自動調整で縮める
        _dropdownLayout.preferredWidth = Mathf.Clamp(
            requiredWidth,
            _defaultWidth,
            _maxWidth);

        _dropdownLayout.preferredHeight = _defaultHeight;
    }

    /// <summary>
    /// ゴール記事のタイトルが2行に収まる最大の文字サイズを設定する
    /// </summary>
    /// <param name="caption">表示欄のテキスト</param>
    /// <param name="captionWidth">表示欄の幅</param>
    /// <param name="maxFontSize">最大の文字サイズ</param>
    /// <returns>2行分の表示に必要な高さ</returns>
    private float FitWrappedFontSize(
        TMP_Text caption,
        float captionWidth,
        float maxFontSize)
    {
        // 文字サイズの自動調整は行数を制限できず、3行以上になるまで縮めることがあるため、文字サイズをここで決める
        caption.enableAutoSizing = false;
        caption.textWrappingMode = TextWrappingModes.Normal;

        float fontSize = maxFontSize;
        caption.fontSize = fontSize;

        // 2行に収まるまで文字サイズを縮める
        while (fontSize > _wrappedMinFontSize &&
            !IsWithinTwoLines(caption, captionWidth))
        {
            fontSize = Mathf.Max(
                fontSize - WRAPPED_FONT_SIZE_STEP,
                _wrappedMinFontSize);

            caption.fontSize = fontSize;
        }

        return GetTwoLineHeight(
            caption,
            captionWidth);
    }

    /// <summary>
    /// ゴール記事のタイトルが現在の文字サイズで2行に収まるか判定する
    /// </summary>
    /// <param name="caption">表示欄のテキスト</param>
    /// <param name="captionWidth">表示欄の幅</param>
    /// <returns>2行に収まる場合はtrue</returns>
    private bool IsWithinTwoLines(
        TMP_Text caption,
        float captionWidth)
    {
        float textHeight =
            caption.GetPreferredValues(
                _goalArticleTitle,
                captionWidth,
                Mathf.Infinity).y;

        return textHeight <=
            GetTwoLineHeight(caption, captionWidth) + LINE_HEIGHT_TOLERANCE;
    }

    /// <summary>
    /// 現在の文字サイズで2行分の表示に必要な高さを取得する
    /// </summary>
    /// <param name="caption">表示欄のテキスト</param>
    /// <param name="captionWidth">表示欄の幅</param>
    /// <returns>2行分の高さ</returns>
    private float GetTwoLineHeight(
        TMP_Text caption,
        float captionWidth)
    {
        return caption.GetPreferredValues(
            TWO_LINE_SAMPLE_TEXT,
            captionWidth,
            Mathf.Infinity).y;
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