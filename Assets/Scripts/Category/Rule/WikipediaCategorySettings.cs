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
    /// 検索対象から除外するサブカテゴリ
    /// </summary>
    [Tooltip("探索しないサブカテゴリ名を指定。サブカテゴリをすべて除外する場合は使わない")]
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
    /// 記事タイトルの節区切り文字
    /// </summary>
    private const char SECTION_SEPARATOR = '#';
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

        _isCollecting = true;

        try
        {
            Debug.Log(
                $"記事一覧の収集を開始します: {_categoryName}",
                this);

            WikipediaCategoryCrawler crawler =
                new WikipediaCategoryCrawler();

            List<string> articles = await crawler.GetArticlesAsync(
                _categoryName,
                CancellationToken.None,
                null,
                _excludedSubCategories,
                CreateExcludedArticleTitleSet(),
                _shouldExcludeAllSubCategories);

            // アセットに保存
            SetArticles(articles);

            Debug.Log(
                $"記事一覧を保存しました: {_categoryName}（{_articles.Count}件）",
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
            _isCollecting = false;
        }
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