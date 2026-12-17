// ======================================================
// GoalUrlProvider.cs
// 作成者   : 高橋一翔
// 作成日時 : 2026-11-30
// 更新日時 : 2026-12-17
// ======================================================

using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

/// <summary>
/// ゴール記事のURLを決定する
/// </summary>
public class GoalUrlProvider : MonoBehaviour
{
    /// <summary>
    /// ゴールの決定方法
    /// </summary>
    public enum GoalSelectionMode
    {
        /// <summary>
        /// URLを直接指定
        /// </summary>
        DirectUrl,

        /// <summary>
        /// カテゴリからランダム選択
        /// </summary>
        Category
    }

    /// <summary>
    /// ゴール記事の取得状態
    /// </summary>
    public enum GoalCalculationState
    {
        /// <summary>
        /// 未実行
        /// </summary>
        NotStarted,

        /// <summary>
        /// 算出中
        /// </summary>
        Calculating,

        /// <summary>
        /// 算出完了
        /// </summary>
        Completed,

        /// <summary>
        /// 算出失敗
        /// </summary>
        Failed
    }

    [Header("ゴール設定")]

    /// <summary>
    /// ゴールの決定方法
    /// </summary>
    [Tooltip("ゴール記事の決定方法")]
    [SerializeField]
    private GoalSelectionMode _selectionMode =
        GoalSelectionMode.DirectUrl;

    /// <summary>
    /// 直接指定するゴールURL一覧
    /// </summary>
    [Tooltip("直接指定するゴール記事URL一覧")]
    [SerializeField]
    private string[] _goalUrls =
    {
    "https://ja.wikipedia.org/wiki/北海道情報専門学校"
};

    /// <summary>
    /// Wikipediaカテゴリの設定一覧
    /// </summary>
    [Header("カテゴリ設定")]
    [Tooltip("カテゴリ名と収集済みの記事一覧を持つ設定アセット一覧")]
    [SerializeField]
    private WikipediaCategorySettings[] _categorySettings;

    /// <summary>
    /// 選択中の直接指定URLのインデックス
    /// </summary>
    private int _selectedUrlIndex;

    /// <summary>
    /// 選択中のカテゴリ設定のインデックス
    /// </summary>
    private int _selectedCategoryIndex;

    /// <summary>
    /// 抽選済みゴール記事URL
    /// </summary>
    private readonly HashSet<string> _selectedGoalUrls =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// ゴール記事の取得状態
    /// </summary>
    private GoalCalculationState _calculationState =
        GoalCalculationState.NotStarted;

    /// <summary>
    /// カテゴリ名ごとのゴール候補の記事一覧
    /// </summary>
    private CategoryArticleCatalog _articleCatalog;

    /// <summary>
    /// 現在のゴール記事を抽選したカテゴリ
    /// </summary>
    private WikipediaCategorySettings _drawnCategory;

    /// <summary>
    /// 現在のゴール記事の、抽選時の記事タイトル
    /// </summary>
    private string _drawnArticleTitle;

    /// <summary>
    /// 現在のゴール決定方法
    /// </summary>
    public GoalSelectionMode SelectionMode => _selectionMode;

    /// <summary>
    /// 直接指定するゴールURL一覧
    /// </summary>
    public IReadOnlyList<string> GoalUrls => _goalUrls;

    /// <summary>
    /// Wikipediaカテゴリの設定一覧
    /// </summary>
    public IReadOnlyList<WikipediaCategorySettings> CategorySettings =>
        _categorySettings;

    /// <summary>
    /// 選択中の直接指定URLのインデックス
    /// </summary>
    public int SelectedUrlIndex => _selectedUrlIndex;

    /// <summary>
    /// 選択中のカテゴリ設定のインデックス
    /// </summary>
    public int SelectedCategoryIndex => _selectedCategoryIndex;

    /// <summary>
    /// 選択中のカテゴリ設定
    /// </summary>
    private WikipediaCategorySettings SelectedCategory =>
        _categorySettings != null &&
        _selectedCategoryIndex >= 0 &&
        _selectedCategoryIndex < _categorySettings.Length
            ? _categorySettings[_selectedCategoryIndex]
            : null;

    /// <summary>
    /// ゴール記事の取得状態
    /// </summary>
    public GoalCalculationState CalculationState =>
        _calculationState;

    /// <summary>
    /// ゴール記事の算出が完了しているか
    /// </summary>
    public bool IsReady =>
        _calculationState == GoalCalculationState.Completed;

    /// <summary>
    /// ゴール記事を算出中か
    /// </summary>
    public bool IsCalculating =>
        _calculationState == GoalCalculationState.Calculating;

    /// <summary>
    /// ゴール記事の算出に失敗したか
    /// </summary>
    public bool IsFailed =>
        _calculationState == GoalCalculationState.Failed;

    /// <summary>
    /// 初期化処理
    /// </summary>
    private void Awake()
    {
        // 保存先のパスを使うため、コンストラクタではなくAwakeで作成する
        _articleCatalog = new CategoryArticleCatalog();
    }

    /// <summary>
    /// 直接指定URLを選択する
    /// </summary>
    /// <param name="index">選択する配列インデックス</param>
    /// <returns>選択に成功したか</returns>
    public bool TrySelectDirectUrl(int index)
    {
        if (IsCalculating ||
            _goalUrls == null ||
            index < 0 ||
            index >= _goalUrls.Length)
        {
            return false;
        }

        // 直接指定モードに切り替える
        _selectionMode = GoalSelectionMode.DirectUrl;
        _selectedUrlIndex = index;

        // ゴール記事を再取得できる状態にする
        _calculationState = GoalCalculationState.NotStarted;
        ClearDrawnArticle();

        return true;
    }

    /// <summary>
    /// カテゴリ設定を選択する
    /// </summary>
    /// <param name="index">選択する配列インデックス</param>
    /// <returns>選択に成功したか</returns>
    public bool TrySelectCategory(int index)
    {
        if (IsCalculating ||
            _categorySettings == null ||
            index < 0 ||
            index >= _categorySettings.Length ||
            _categorySettings[index] == null ||
            !_categorySettings[index].HasArticles)
        {
            return false;
        }

        // カテゴリ指定モードに切り替える
        _selectionMode = GoalSelectionMode.Category;
        _selectedCategoryIndex = index;

        // ゴール記事を再取得できる状態にする
        _calculationState = GoalCalculationState.NotStarted;
        ClearDrawnArticle();

        return true;
    }

    /// <summary>
    /// ゴール記事を取得する
    /// </summary>
    /// <param name="cancellationToken">キャンセルトークン</param>
    /// <returns>決定したゴール記事</returns>
    public UniTask<GoalArticleData> GetGoalArticleAsync(
        CancellationToken cancellationToken)
    {
        if (IsCalculating)
        {
            throw new InvalidOperationException(
                "ゴール記事は現在算出中です。");
        }

        if (IsReady)
        {
            throw new InvalidOperationException(
                "ゴール記事はすでに算出されています。");
        }

        _calculationState = GoalCalculationState.Calculating;

        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            GoalArticleData goalArticle;

            // URL直接指定モード
            if (_selectionMode == GoalSelectionMode.DirectUrl)
            {
                goalArticle = GetGoalArticleFromUrl();
            }
            // カテゴリ検索モード
            else if (_selectionMode == GoalSelectionMode.Category)
            {
                goalArticle = GetRandomGoalArticle();

                // 抽選済みURLに追加
                _selectedGoalUrls.Add(goalArticle.Url);
            }
            else
            {
                throw new InvalidOperationException(
                    "ゴールの決定方法が正しくありません。");
            }

            _calculationState = GoalCalculationState.Completed;

            // 記事一覧はビルドに含まれているため通信せずに決まるが、呼び出し側は非同期のまま扱えるようにしておく
            return UniTask.FromResult(goalArticle);
        }
        catch (OperationCanceledException)
        {
            _calculationState = GoalCalculationState.NotStarted;
            throw;
        }
        catch
        {
            _calculationState = GoalCalculationState.Failed;
            throw;
        }
    }

    /// <summary>
    /// ゴール記事を再抽選する
    /// </summary>
    /// <param name="cancellationToken">キャンセルトークン</param>
    /// <returns>再抽選したゴール記事</returns>
    public UniTask<GoalArticleData> RerollGoalArticleAsync(
        CancellationToken cancellationToken)
    {
        // カテゴリ選択モード以外では再抽選しない
        if (_selectionMode != GoalSelectionMode.Category)
        {
            throw new InvalidOperationException(
                "カテゴリ選択モード以外では再抽選できません。");
        }

        // 算出中は再抽選しない
        if (IsCalculating)
        {
            throw new InvalidOperationException(
                "ゴール記事は現在算出中です。");
        }

        // 初回抽選が完了していない場合は再抽選しない
        if (!IsReady)
        {
            throw new InvalidOperationException(
                "ゴール記事が決定されていません。");
        }

        cancellationToken.ThrowIfCancellationRequested();

        // 再抽選に失敗しても直前のゴール記事は有効なため、取得状態は算出完了のまま変えない
        GoalArticleData goalArticle = GetRandomGoalArticle();

        // 抽選済みURLに追加
        _selectedGoalUrls.Add(goalArticle.Url);

        return UniTask.FromResult(goalArticle);
    }

    /// <summary>
    /// APIで取得したゴール記事の正式な情報を反映する
    /// カテゴリから抽選した記事のタイトルが正式なタイトルと異なる場合は、記事一覧のタイトルを差し替える
    /// </summary>
    /// <param name="canonicalArticle">APIで取得した正式な記事情報</param>
    public void ApplyCanonicalGoalArticle(GoalArticleData canonicalArticle)
    {
        // カテゴリから抽選した記事以外は差し替えない
        if (_selectionMode != GoalSelectionMode.Category ||
            _drawnCategory == null ||
            string.IsNullOrEmpty(_drawnArticleTitle) ||
            string.IsNullOrWhiteSpace(canonicalArticle.Title))
        {
            return;
        }

        // 再抽選で同じ記事が選ばれないよう、正式なURLも抽選済みにする
        _selectedGoalUrls.Add(canonicalArticle.Url);

        if (canonicalArticle.Title == _drawnArticleTitle)
        {
            return;
        }

        Debug.Log(
            $"ゴール記事のタイトルを差し替えます: {_drawnArticleTitle} → {canonicalArticle.Title}（{_drawnCategory.CategoryName}）",
            this);

        // 記事一覧のタイトルを差し替え、重複があれば削除する
        _articleCatalog.ReplaceTitle(
            _drawnCategory,
            _drawnArticleTitle,
            canonicalArticle.Title);

        _drawnArticleTitle = canonicalArticle.Title;
    }

    /// <summary>
    /// 選択中のURLからゴール記事を取得する
    /// </summary>
    /// <returns>ゴール記事</returns>
    private GoalArticleData GetGoalArticleFromUrl()
    {
        if (_goalUrls == null ||
            _selectedUrlIndex < 0 ||
            _selectedUrlIndex >= _goalUrls.Length)
        {
            throw new InvalidOperationException(
                "ゴールURLが設定されていません。");
        }

        string goalUrl = _goalUrls[_selectedUrlIndex];

        if (!WikipediaUrlUtility.TryGetArticleTitle(
            goalUrl,
            out string articleTitle))
        {
            throw new InvalidOperationException(
                $"ゴールURLが正しくありません: {goalUrl}");
        }

        return new GoalArticleData(articleTitle, goalUrl);
    }

    /// <summary>
    /// 選択中のカテゴリの収集済み記事からランダムにゴールを決定する
    /// </summary>
    /// <returns>ランダムに選択したゴール記事</returns>
    private GoalArticleData GetRandomGoalArticle()
    {
        WikipediaCategorySettings category = SelectedCategory;

        if (category == null)
        {
            throw new InvalidOperationException(
                "検索対象のカテゴリが設定されていません。");
        }

        if (!category.HasArticles)
        {
            throw new InvalidOperationException(
                $"カテゴリの記事一覧が収集されていません: {category.CategoryName}");
        }

        // 除外記事は収集後に追加されることもあるため、抽選時にも除外する
        HashSet<string> excludedTitles =
            category.CreateExcludedArticleTitleSet();

        // 抽選済みURLと除外記事を除いた候補を作成
        List<GoalArticleData> candidates =
            new List<GoalArticleData>();

        foreach (string articleTitle in _articleCatalog.GetArticles(category))
        {
            // 除外記事は候補にしない
            if (excludedTitles.Contains(articleTitle))
            {
                continue;
            }

            // 記事URLを作成
            string articleUrl = CreateArticleUrl(articleTitle);

            // 抽選済みの記事は候補から除外
            if (_selectedGoalUrls.Contains(articleUrl))
            {
                continue;
            }

            candidates.Add(
                new GoalArticleData(
                    articleTitle,
                    articleUrl));
        }

        // 抽選可能な記事がない場合は終了
        if (candidates.Count == 0)
        {
            throw new InvalidOperationException(
                "抽選可能なゴール記事がありません。");
        }

        // 未抽選の記事からランダムに選択
        GoalArticleData goalArticle = candidates[
            UnityEngine.Random.Range(0, candidates.Count)];

        // ゲーム開始時に正式なタイトルと比べるため、抽選元を覚えておく
        _drawnCategory = category;
        _drawnArticleTitle = goalArticle.Title;

        return goalArticle;
    }

    /// <summary>
    /// 抽選元の記録を消す
    /// </summary>
    private void ClearDrawnArticle()
    {
        _drawnCategory = null;
        _drawnArticleTitle = null;
    }

    /// <summary>
    /// 記事タイトルからWikipediaのURLを作成する
    /// </summary>
    /// <param name="articleTitle">記事タイトル</param>
    /// <returns>記事URL</returns>
    private string CreateArticleUrl(string articleTitle)
    {
        return "https://ja.wikipedia.org/wiki/" +
               Uri.EscapeDataString(
                   articleTitle.Replace(' ', '_'));
    }
}