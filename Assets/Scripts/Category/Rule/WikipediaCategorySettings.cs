// ======================================================
// WikipediaCategorySettings.cs
// 作成者   : 高橋一翔
// 作成日時 : 2026-11-30
// 更新日時 : 2026-12-17
// ======================================================

using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using System.Threading;
using UnityEditor;
using Cysharp.Threading.Tasks;
// UniTaskにも同名のProgressがあるため、エディタの進捗表示を明示する
using Progress = UnityEditor.Progress;
#endif

/// <summary>
/// Wikipediaカテゴリの探索設定と、収集済みの記事一覧を管理する
/// </summary>
[CreateAssetMenu(
    fileName = "WikipediaCategorySettings",
    menuName = "Wikipedia/Category Settings")]
public class WikipediaCategorySettings : ScriptableObject
{
    /// <summary>
    /// 検索対象のカテゴリ
    /// </summary>
    [Header("カテゴリ設定")]
    [Tooltip("検索対象のWikipediaカテゴリ名")]
    [SerializeField]
    private string _categoryName;

    /// <summary>
    /// サブカテゴリをすべて除外するか
    /// </summary>
    [Tooltip("ONにすると、サブカテゴリを探索せず、このカテゴリ直下の記事だけを収集する")]
    [SerializeField]
    private bool _shouldExcludeAllSubCategories;

    /// <summary>
    /// 指定したカテゴリ直下の記事をすべて除外するか
    /// </summary>
    [Tooltip("ONにすると、このカテゴリ直下の記事を収集せず、サブカテゴリ内の記事だけを収集する。直下の記事でもサブカテゴリに含まれていれば収集する")]
    [SerializeField]
    private bool _shouldExcludeRootArticles;

    /// <summary>
    /// 検索対象から除外するサブカテゴリ
    /// </summary>
    [Tooltip("探索しないサブカテゴリ名を指定。右上のメニューの「サブカテゴリをすべて除外リストに追加」で全件を並べられる。サブカテゴリをすべて除外する場合は使わない")]
    [SerializeField]
    private List<string> _excludedSubCategories =
        new List<string>();

    /// <summary>
    /// ゴール候補から除外する記事のURL
    /// </summary>
    [Tooltip("ゴール候補にしない記事のURL（https://ja.wikipedia.org/wiki/〜）を指定。収集時と抽選時の両方で除外する")]
    [SerializeField]
    private List<string> _excludedArticleUrls =
        new List<string>();

    /// <summary>
    /// 収集済みの記事タイトル一覧
    /// </summary>
    [Header("収集済み記事")]
    [Tooltip("ゴール候補となる記事タイトル一覧。右上のメニューの「記事一覧を収集」で更新する")]
    [SerializeField]
    private List<string> _articles =
        new List<string>();

#if UNITY_EDITOR
    /// <summary>
    /// 記事一覧を収集中か
    /// </summary>
    [NonSerialized]
    private bool _isCollecting;

    /// <summary>
    /// 収集の進捗表示のID
    /// </summary>
    [NonSerialized]
    private int _progressId;

    /// <summary>
    /// 収集のキャンセル用トークンソース
    /// </summary>
    [NonSerialized]
    private CancellationTokenSource _collectCancellation;

    /// <summary>
    /// 記事タイトルの節区切り文字
    /// </summary>
    private const char SECTION_SEPARATOR = '#';

    /// <summary>
    /// カテゴリ名前空間の接頭辞
    /// </summary>
    private const string CATEGORY_PREFIX = "Category:";
#endif

    /// <summary>
    /// 検索対象のカテゴリ名
    /// </summary>
    public string CategoryName => _categoryName;

    /// <summary>
    /// サブカテゴリをすべて除外するか
    /// </summary>
    public bool ShouldExcludeAllSubCategories =>
        _shouldExcludeAllSubCategories;

    /// <summary>
    /// 指定したカテゴリ直下の記事をすべて除外するか
    /// </summary>
    public bool ShouldExcludeRootArticles =>
        _shouldExcludeRootArticles;

    /// <summary>
    /// 除外するサブカテゴリ一覧
    /// </summary>
    public IReadOnlyList<string> ExcludedSubCategories =>
        _excludedSubCategories;

    /// <summary>
    /// 収集済みの記事タイトル一覧
    /// </summary>
    public IReadOnlyList<string> Articles => _articles;

    /// <summary>
    /// 収集済みの記事があるか
    /// </summary>
    public bool HasArticles =>
        _articles != null &&
        _articles.Count > 0;

    /// <summary>
    /// 除外する記事のタイトル一覧を作成する
    /// URLのエンコードの有無や大文字・小文字の違いを吸収するため、URLを記事タイトルに変換して比較に使う
    /// </summary>
    /// <returns>除外する記事タイトルの集合</returns>
    public HashSet<string> CreateExcludedArticleTitleSet()
    {
        // Wikipediaのタイトルは大文字・小文字を区別するため、完全一致で比較する
        HashSet<string> excludedTitles =
            new HashSet<string>(StringComparer.Ordinal);

        if (_excludedArticleUrls == null)
        {
            return excludedTitles;
        }

        foreach (string excludedArticleUrl in _excludedArticleUrls)
        {
            if (string.IsNullOrWhiteSpace(excludedArticleUrl))
            {
                continue;
            }

            // URLから記事タイトルを取得する（「_」は空白になる）
            if (!WikipediaArticleValidator.TryValidateArticleUrl(
                excludedArticleUrl.Trim(),
                out GoalArticleData articleData))
            {
                Debug.LogWarning(
                    $"除外記事のURLが正しくありません: {excludedArticleUrl}",
                    this);

                continue;
            }

            excludedTitles.Add(articleData.Title);
        }

        return excludedTitles;
    }

#if UNITY_EDITOR
    /// <summary>
    /// Wikipediaからカテゴリ内の記事を収集し、このアセットに保存する
    /// </summary>
    [ContextMenu("記事一覧を収集")]
    private void CollectArticles()
    {
        CollectArticlesAsync().Forget();
    }

    /// <summary>
    /// 収集中は「記事一覧を収集」をメニューで選べないようにする
    /// </summary>
    /// <returns>選べる場合はtrue</returns>
    [ContextMenu("記事一覧を収集", true)]
    private bool CanCollectArticles()
    {
        return !_isCollecting;
    }

    /// <summary>
    /// Wikipediaからカテゴリ内の記事を非同期で収集し、このアセットに保存する
    /// </summary>
    private async UniTaskVoid CollectArticlesAsync()
    {
        // 多重実行を防止
        if (_isCollecting)
        {
            Debug.LogWarning(
                "記事一覧を収集中です。",
                this);

            return;
        }

        // カテゴリ名を確認
        if (string.IsNullOrWhiteSpace(_categoryName))
        {
            Debug.LogError(
                "カテゴリ名が設定されていません。",
                this);

            return;
        }

        // 両方ONだと収集対象の記事がなくなる
        if (_shouldExcludeAllSubCategories &&
            _shouldExcludeRootArticles)
        {
            Debug.LogError(
                "サブカテゴリと直下の記事を両方除外する設定になっています。どちらかをOFFにしてください。",
                this);

            return;
        }

        CancellationToken cancellationToken =
            StartCollecting("記事一覧を収集");

        Progress.Status resultStatus = Progress.Status.Failed;

        try
        {
            Debug.Log(
                $"記事一覧の収集を開始します: {_categoryName}",
                this);

            WikipediaCategoryCrawler crawler =
                new WikipediaCategoryCrawler(
                    OnRateLimited,
                    OnRateLimitResolved);

            List<string> articles = await crawler.GetArticlesAsync(
                _categoryName,
                cancellationToken,
                articleCount => ReportProgress($"記事 {articleCount}件を収集"),
                _excludedSubCategories,
                CreateExcludedArticleTitleSet(),
                _shouldExcludeAllSubCategories,
                _shouldExcludeRootArticles);

            // アセットに保存
            SetArticles(articles);

            resultStatus = Progress.Status.Succeeded;

            Debug.Log(
                $"記事一覧を保存しました: {_categoryName}（{_articles.Count}件）",
                this);
        }
        catch (OperationCanceledException)
        {
            resultStatus = Progress.Status.Canceled;

            Debug.LogWarning(
                $"記事一覧の収集をキャンセルしました。記事一覧は更新していません: {_categoryName}",
                this);
        }
        catch (Exception exception)
        {
            Debug.LogError(
                $"記事一覧の収集に失敗しました: {_categoryName}\n{exception}",
                this);
        }
        finally
        {
            FinishCollecting(resultStatus);
        }
    }

    /// <summary>
    /// Wikipediaからカテゴリ配下のサブカテゴリをすべて収集し、除外リストに追加する
    /// 一部のサブカテゴリだけを探索したいときに、全件を並べてから残したいものを消す使い方を想定する
    /// </summary>
    [ContextMenu("サブカテゴリをすべて除外リストに追加")]
    private void CollectSubCategories()
    {
        CollectSubCategoriesAsync().Forget();
    }

    /// <summary>
    /// 収集中は「サブカテゴリをすべて除外リストに追加」をメニューで選べないようにする
    /// </summary>
    /// <returns>選べる場合はtrue</returns>
    [ContextMenu("サブカテゴリをすべて除外リストに追加", true)]
    private bool CanCollectSubCategories()
    {
        return !_isCollecting;
    }

    /// <summary>
    /// Wikipediaからカテゴリ配下のサブカテゴリを非同期ですべて収集し、除外リストに追加する
    /// </summary>
    private async UniTaskVoid CollectSubCategoriesAsync()
    {
        // 記事一覧の収集と同時に実行しない
        if (_isCollecting)
        {
            Debug.LogWarning(
                "収集中です。",
                this);

            return;
        }

        // カテゴリ名を確認
        if (string.IsNullOrWhiteSpace(_categoryName))
        {
            Debug.LogError(
                "カテゴリ名が設定されていません。",
                this);

            return;
        }

        CancellationToken cancellationToken =
            StartCollecting("サブカテゴリを収集");

        Progress.Status resultStatus = Progress.Status.Failed;

        try
        {
            Debug.Log(
                $"サブカテゴリの収集を開始します: {_categoryName}",
                this);

            WikipediaCategoryCrawler crawler =
                new WikipediaCategoryCrawler(
                    OnRateLimited,
                    OnRateLimitResolved);

            List<string> subCategories =
                await crawler.GetSubCategoriesAsync(
                    _categoryName,
                    cancellationToken,
                    _excludedSubCategories,
                    subCategoryCount => ReportProgress($"サブカテゴリ {subCategoryCount}件を収集"));

            // 除外リストに追加して保存
            int addedCount = AddExcludedSubCategories(subCategories);

            resultStatus = Progress.Status.Succeeded;

            Debug.Log(
                $"サブカテゴリを除外リストに追加しました: {_categoryName}（{addedCount}件追加、合計{_excludedSubCategories.Count}件）",
                this);
        }
        catch (OperationCanceledException)
        {
            resultStatus = Progress.Status.Canceled;

            Debug.LogWarning(
                $"サブカテゴリの収集をキャンセルしました。除外リストは更新していません: {_categoryName}",
                this);
        }
        catch (Exception exception)
        {
            Debug.LogError(
                $"サブカテゴリの収集に失敗しました: {_categoryName}\n{exception}",
                this);
        }
        finally
        {
            FinishCollecting(resultStatus);
        }
    }

    /// <summary>
    /// 収集を開始し、エディタ右下とBackground Tasksウィンドウに進捗を表示する
    /// 進捗表示のキャンセルボタンで収集を止められるようにする
    /// </summary>
    /// <param name="progressName">進捗表示の名前</param>
    /// <returns>収集のキャンセルトークン</returns>
    private CancellationToken StartCollecting(string progressName)
    {
        _isCollecting = true;
        _collectCancellation = new CancellationTokenSource();

        _progressId = Progress.Start(
            $"{progressName}: {_categoryName}",
            "開始しています",
            Progress.Options.Indefinite);

        Progress.RegisterCancelCallback(
            _progressId,
            () =>
            {
                _collectCancellation?.Cancel();

                return true;
            });

        return _collectCancellation.Token;
    }

    /// <summary>
    /// 収集の進捗表示の説明を更新する
    /// </summary>
    /// <param name="description">表示する説明</param>
    private void ReportProgress(string description)
    {
        if (!Progress.Exists(_progressId))
        {
            return;
        }

        Progress.SetDescription(
            _progressId,
            description);
    }

    /// <summary>
    /// API制限で収集を中断したことを表示する
    /// </summary>
    /// <param name="retryCount">再試行の回数</param>
    private void OnRateLimited(int retryCount)
    {
        ReportProgress(
            $"API制限のため中断中。{WikipediaCategorySearchClient.RATE_LIMIT_RETRY_INTERVAL_SECONDS}秒後に再試行します（{retryCount}回目）");

        // 同じ中断で何度もログを出さないよう、最初の1回だけ出す
        if (retryCount != 1)
        {
            return;
        }

        Debug.LogWarning(
            $"API制限を受けたため収集を中断しました。{WikipediaCategorySearchClient.RATE_LIMIT_RETRY_INTERVAL_SECONDS}秒おきに再試行します: {_categoryName}",
            this);
    }

    /// <summary>
    /// API制限による中断から収集を再開したことを表示する
    /// </summary>
    private void OnRateLimitResolved()
    {
        ReportProgress("API制限が解除されたため再開しました");

        Debug.Log(
            $"API制限が解除されたため収集を再開しました: {_categoryName}",
            this);
    }

    /// <summary>
    /// 収集を終了し、進捗表示に結果を反映する
    /// </summary>
    /// <param name="resultStatus">収集の結果</param>
    private void FinishCollecting(Progress.Status resultStatus)
    {
        if (Progress.Exists(_progressId))
        {
            Progress.Finish(
                _progressId,
                resultStatus);
        }

        _collectCancellation?.Dispose();
        _collectCancellation = null;
        _isCollecting = false;
    }

    /// <summary>
    /// サブカテゴリを除外リストの末尾に追加してアセットに保存する
    /// 手で並べた既存の項目は残し、すでにある項目は重複して追加しない
    /// </summary>
    /// <param name="subCategories">追加するサブカテゴリ名</param>
    /// <returns>追加した件数</returns>
    private int AddExcludedSubCategories(IEnumerable<string> subCategories)
    {
        // 既存の項目を、「Category:」の有無と前後の空白を除いて比較できるようにする
        HashSet<string> existingSubCategories =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (_excludedSubCategories != null)
        {
            foreach (string excludedSubCategory in _excludedSubCategories)
            {
                if (string.IsNullOrWhiteSpace(excludedSubCategory))
                {
                    continue;
                }

                existingSubCategories.Add(
                    RemoveCategoryPrefix(excludedSubCategory));
            }
        }

        List<string> addingSubCategories = new List<string>();

        foreach (string subCategory in subCategories)
        {
            if (string.IsNullOrWhiteSpace(subCategory))
            {
                continue;
            }

            string subCategoryName = RemoveCategoryPrefix(subCategory);

            if (existingSubCategories.Add(subCategoryName))
            {
                addingSubCategories.Add(subCategoryName);
            }
        }

        if (addingSubCategories.Count == 0)
        {
            return 0;
        }

        Undo.RecordObject(this, "除外サブカテゴリを追加");

        if (_excludedSubCategories == null)
        {
            _excludedSubCategories = new List<string>();
        }

        _excludedSubCategories.AddRange(addingSubCategories);

        EditorUtility.SetDirty(this);
        AssetDatabase.SaveAssetIfDirty(this);

        return addingSubCategories.Count;
    }

    /// <summary>
    /// カテゴリ名から「Category:」と前後の空白を取り除く
    /// </summary>
    /// <param name="categoryName">カテゴリ名</param>
    /// <returns>「Category:」を除いたカテゴリ名</returns>
    private static string RemoveCategoryPrefix(string categoryName)
    {
        string trimmedName = categoryName.Trim();

        if (trimmedName.StartsWith(
            CATEGORY_PREFIX,
            StringComparison.OrdinalIgnoreCase))
        {
            return trimmedName.Substring(CATEGORY_PREFIX.Length).Trim();
        }

        return trimmedName;
    }

    /// <summary>
    /// 記事一覧を設定してアセットに保存する
    /// </summary>
    /// <param name="articles">記事タイトル一覧</param>
    internal void SetArticles(IEnumerable<string> articles)
    {
        List<string> validArticles = new List<string>();

        if (articles != null)
        {
            foreach (string article in articles)
            {
                // 空欄と節を含むタイトルは記事として扱わない
                if (string.IsNullOrWhiteSpace(article) ||
                    article.Contains(SECTION_SEPARATOR))
                {
                    continue;
                }

                validArticles.Add(article);
            }
        }

        // 差分が見やすいように並び順を固定する
        validArticles.Sort(StringComparer.Ordinal);

        Undo.RecordObject(this, "記事一覧を更新");

        _articles = validArticles;

        EditorUtility.SetDirty(this);
        AssetDatabase.SaveAssetIfDirty(this);
    }

    /// <summary>
    /// 記事タイトルを正式なタイトルに差し替えてアセットに保存する
    /// 正式なタイトルがすでにある場合は、修正前のタイトルを削除して重複させない
    /// </summary>
    /// <param name="beforeTitle">修正前の記事タイトル</param>
    /// <param name="afterTitle">修正後の記事タイトル</param>
    internal void ReplaceArticleTitle(
        string beforeTitle,
        string afterTitle)
    {
        if (_articles == null ||
            string.IsNullOrWhiteSpace(afterTitle) ||
            beforeTitle == afterTitle)
        {
            return;
        }

        // 修正前のタイトルがない場合は何もしない
        if (!_articles.Contains(beforeTitle))
        {
            return;
        }

        Undo.RecordObject(this, "記事タイトルを差し替え");

        _articles.Remove(beforeTitle);

        // 正式なタイトルがまだない場合だけ、並び順を保って追加する
        // 手で編集されて並び順が崩れていても重複しないよう、存在確認は全件で行う
        if (!_articles.Contains(afterTitle))
        {
            int insertIndex = _articles.BinarySearch(
                afterTitle,
                StringComparer.Ordinal);

            _articles.Insert(
                insertIndex < 0 ? ~insertIndex : insertIndex,
                afterTitle);
        }

        EditorUtility.SetDirty(this);
        AssetDatabase.SaveAssetIfDirty(this);
    }
#endif
}