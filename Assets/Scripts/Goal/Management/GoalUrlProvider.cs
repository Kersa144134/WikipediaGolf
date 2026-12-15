// ======================================================
// GoalUrlProvider.cs
// 作成者   : 高橋一翔
// 作成日時 : 2026-11-30
// 更新日時 : 2026-12-15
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
    /// Wikipediaカテゴリの探索設定一覧
    /// </summary>
    [Header("カテゴリ設定")]
    [Tooltip("カテゴリ名と除外サブカテゴリを管理する設定アセット一覧")]
    [SerializeField]
    private WikipediaCategorySettings[] _categorySettings;

    /// <summary>
    /// カテゴリ探索クラス
    /// </summary>
    private WikipediaCategoryCrawler _categoryCrawler;

    /// <summary>
    /// カテゴリキャッシュ
    /// </summary>
    private WikipediaCategoryCache _categoryCache;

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
    /// 現在のゴール決定方法
    /// </summary>
    public GoalSelectionMode SelectionMode => _selectionMode;

    /// <summary>
    /// 直接指定するゴールURL一覧
    /// </summary>
    public IReadOnlyList<string> GoalUrls => _goalUrls;

    /// <summary>
    /// Wikipediaカテゴリの探索設定一覧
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
    /// 選択中のカテゴリ名
    /// </summary>
    private string CategoryName =>
        _categorySettings != null &&
        _selectedCategoryIndex >= 0 &&
        _selectedCategoryIndex < _categorySettings.Length &&
        _categorySettings[_selectedCategoryIndex] != null
            ? _categorySettings[_selectedCategoryIndex].CategoryName
            : string.Empty;

    /// <summary>
    /// 選択中のカテゴリの除外サブカテゴリ一覧
    /// </summary>
    private IReadOnlyList<string> ExcludedSubCategories =>
        _categorySettings != null &&
        _selectedCategoryIndex >= 0 &&
        _selectedCategoryIndex < _categorySettings.Length &&
        _categorySettings[_selectedCategoryIndex] != null
            ? _categorySettings[_selectedCategoryIndex].ExcludedSubCategories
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
    /// Inspectorで指定したカテゴリのキャッシュを削除する
    /// </summary>
    [ContextMenu("指定カテゴリのキャッシュを削除")]
    public void ResetCategoryCache()
    {
        // カテゴリ探索中は削除しない
        if (IsCalculating)
        {
            Debug.LogWarning(
                "カテゴリ探索中はキャッシュを削除できません。",
                this);

            return;
        }

        // カテゴリ設定が存在しない場合は処理しない
        if (_categorySettings == null ||
            string.IsNullOrWhiteSpace(CategoryName))
        {
            Debug.LogWarning(
                "カテゴリ設定が指定されていません。",
                this);

            return;
        }

        // キャッシュを初期化
        InitializeCategoryCache();

        // 現在の除外設定に対応するキャッシュキーを取得
        string cacheKey = GetCategoryCacheKey();

        // 指定カテゴリのキャッシュを削除
        if (!_categoryCache.Remove(cacheKey))
        {
            Debug.LogWarning(
                $"カテゴリキャッシュが見つかりません: {cacheKey}",
                this);

            return;
        }

        // ゴール記事の取得状態を初期化
        _calculationState = GoalCalculationState.NotStarted;

        Debug.Log(
            $"カテゴリキャッシュを削除しました: {cacheKey}",
            this);
    }

    /// <summary>
    /// 初期化処理
    /// </summary>
    private void Awake()
    {
        _categoryCrawler = new WikipediaCategoryCrawler();

        InitializeCategoryCache();
    }

    /// <summary>
    /// カテゴリキャッシュを初期化する
    /// </summary>
    private void InitializeCategoryCache()
    {
        if (_categoryCache != null)
        {
            return;
        }

        _categoryCache = new WikipediaCategoryCache();
        _categoryCache.Load();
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
            string.IsNullOrWhiteSpace(
                _categorySettings[index].CategoryName))
        {
            return false;
        }

        // カテゴリ指定モードに切り替える
        _selectionMode = GoalSelectionMode.Category;
        _selectedCategoryIndex = index;

        // ゴール記事を再取得できる状態にする
        _calculationState = GoalCalculationState.NotStarted;

        return true;
    }

    /// <summary>
    /// ゴール記事を非同期で取得する
    /// </summary>
    /// <param name="cancellationToken">キャンセルトークン</param>
    /// <returns>決定したゴール記事</returns>
    public async UniTask<GoalArticleData> GetGoalArticleAsync(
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
            GoalArticleData goalArticle;

            // URL直接指定モード
            if (_selectionMode == GoalSelectionMode.DirectUrl)
            {
                goalArticle = GetGoalArticleFromUrl();
            }
            // カテゴリ検索モード
            else if (_selectionMode == GoalSelectionMode.Category)
            {
                goalArticle = await GetRandomGoalArticleAsync(
                    cancellationToken,
                    false);
            }
            else
            {
                throw new InvalidOperationException(
                    "ゴールの決定方法が正しくありません。");
            }

            cancellationToken.ThrowIfCancellationRequested();

            // カテゴリ抽選の場合は抽選済みURLに追加
            if (_selectionMode == GoalSelectionMode.Category)
            {
                _selectedGoalUrls.Add(goalArticle.Url);
            }

            _calculationState = GoalCalculationState.Completed;

            return goalArticle;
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
    public async UniTask<GoalArticleData> RerollGoalArticleAsync(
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

        _calculationState = GoalCalculationState.Calculating;

        try
        {
            // キャッシュのみを使用して再抽選
            GoalArticleData goalArticle =
                await GetRandomGoalArticleAsync(
                    cancellationToken,
                    true);

            cancellationToken.ThrowIfCancellationRequested();

            // 抽選済みURLに追加
            _selectedGoalUrls.Add(goalArticle.Url);

            _calculationState = GoalCalculationState.Completed;

            return goalArticle;
        }
        catch (OperationCanceledException)
        {
            _calculationState = GoalCalculationState.NotStarted;
            throw;
        }
        catch
        {
            // 再抽選に失敗しても直前のゴール記事は有効なため、算出完了状態に戻して再抽選を続けられるようにする
            _calculationState = GoalCalculationState.Completed;
            throw;
        }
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
    /// カテゴリ内の記事からランダムにゴールを決定する
    /// </summary>
    /// <param name="cancellationToken">キャンセルトークン</param>
    /// <param name="requireCache">キャッシュ必須か</param>
    /// <returns>ランダムに選択したゴール記事</returns>
    private async UniTask<GoalArticleData>
        GetRandomGoalArticleAsync(
            CancellationToken cancellationToken,
            bool requireCache)
    {
        if (string.IsNullOrWhiteSpace(CategoryName))
        {
            throw new InvalidOperationException(
                "検索対象のカテゴリが設定されていません。");
        }

        // 現在の除外設定に対応するキャッシュキーを取得
        string cacheKey = GetCategoryCacheKey();

        // キャッシュの有無を確認
        if (!_categoryCache.TryGetArticles(
            cacheKey,
            out List<string> articles))
        {
            // 再抽選時はキャッシュがなければ処理しない
            if (requireCache)
            {
                throw new InvalidOperationException(
                    $"再抽選に必要なカテゴリキャッシュがありません: {cacheKey}");
            }

            // キャッシュがない場合のみカテゴリを収集
            Debug.Log(
                $"カテゴリの収集を開始します: {CategoryName}",
                this);

            articles = await _categoryCrawler.GetArticlesAsync(
                CategoryName,
                cancellationToken,
                OnArticleCollected,
                ExcludedSubCategories);

            cancellationToken.ThrowIfCancellationRequested();

            // 収集結果をキャッシュに保存
            _categoryCache.SetArticles(
                cacheKey,
                articles);
        }
        else
        {
            Debug.Log(
                $"カテゴリキャッシュを使用します: {cacheKey}",
                this);
        }

        cancellationToken.ThrowIfCancellationRequested();

        if (articles.Count == 0)
        {
            throw new InvalidOperationException(
                $"カテゴリ内に記事がありません: {CategoryName}");
        }

        // 抽選済みURLを除いた候補を作成
        List<GoalArticleData> candidates =
            new List<GoalArticleData>();

        foreach (string articleTitle in articles)
        {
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

        cancellationToken.ThrowIfCancellationRequested();

        // 未抽選の記事からランダムに選択
        return candidates[
            UnityEngine.Random.Range(0, candidates.Count)];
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

    /// <summary>
    /// カテゴリキャッシュ用のキーを取得する
    /// </summary>
    /// <returns>除外設定を含むキャッシュキー</returns>
    private string GetCategoryCacheKey()
    {
        if (ExcludedSubCategories == null ||
            ExcludedSubCategories.Count == 0)
        {
            return CategoryName;
        }

        // 空欄を除いた除外カテゴリ一覧を作成
        List<string> excludedCategories = new List<string>();

        foreach (string category in ExcludedSubCategories)
        {
            if (string.IsNullOrWhiteSpace(category))
            {
                continue;
            }

            string normalizedCategory = category.Trim();

            if (!excludedCategories.Contains(normalizedCategory))
            {
                excludedCategories.Add(normalizedCategory);
            }
        }

        // 除外設定がない場合は従来のキーを使用
        if (excludedCategories.Count == 0)
        {
            return CategoryName;
        }

        // 並び順によるキャッシュの重複を防止
        excludedCategories.Sort(StringComparer.OrdinalIgnoreCase);

        return CategoryName +
               "|Excluded|" +
               string.Join("|", excludedCategories);
    }

    /// <summary>
    /// 記事の収集数が更新されたときの処理
    /// </summary>
    /// <param name="count">現在の収集記事数</param>
    private void OnArticleCollected(int count)
    {
        Debug.Log($"ゴール記事の収集数: {count}件", this);
    }
}