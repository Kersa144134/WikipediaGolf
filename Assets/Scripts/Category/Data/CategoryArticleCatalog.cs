// ======================================================
// CategoryArticleCatalog.cs
// 作成者   : 高橋一翔
// 作成日時 : 2026-12-17
// 更新日時 : 2026-12-17
// ======================================================

using System;
using System.Collections.Generic;

/// <summary>
/// ゴール候補の記事一覧を、カテゴリ名をキーにして管理する
/// 記事タイトルの差し替えと、差し替えで生じた重複の削除はこの一覧の上で行う
/// </summary>
internal class CategoryArticleCatalog
{
    /// <summary>
    /// カテゴリ名ごとの記事タイトル一覧
    /// </summary>
    private readonly Dictionary<string, List<string>> _articlesByCategory =
        new Dictionary<string, List<string>>(StringComparer.Ordinal);

#if !UNITY_EDITOR
    /// <summary>
    /// ビルドで記事タイトルの修正内容を保存する
    /// </summary>
    private readonly ArticleTitleCorrectionStore _correctionStore;
#endif

    /// <summary>
    /// コンストラクタ
    /// </summary>
    internal CategoryArticleCatalog()
    {
#if !UNITY_EDITOR
        // ビルドでは前回までの修正内容を読み込んでおく
        _correctionStore = new ArticleTitleCorrectionStore();
        _correctionStore.Load();
#endif
    }

    /// <summary>
    /// カテゴリの記事タイトル一覧を取得する
    /// </summary>
    /// <param name="category">カテゴリ設定</param>
    /// <returns>記事タイトル一覧</returns>
    internal IReadOnlyList<string> GetArticles(
        WikipediaCategorySettings category)
    {
        return GetOrCreateArticles(category);
    }

    /// <summary>
    /// 記事タイトルを正式なタイトルに差し替え、保存する
    /// 同じカテゴリに正式なタイトルがすでにある場合は、修正前のタイトルを削除する
    /// </summary>
    /// <param name="category">カテゴリ設定</param>
    /// <param name="beforeTitle">修正前の記事タイトル</param>
    /// <param name="afterTitle">修正後の記事タイトル</param>
    internal void ReplaceTitle(
        WikipediaCategorySettings category,
        string beforeTitle,
        string afterTitle)
    {
        if (category == null ||
            string.IsNullOrWhiteSpace(beforeTitle) ||
            string.IsNullOrWhiteSpace(afterTitle) ||
            beforeTitle == afterTitle)
        {
            return;
        }

        // プレイ中の一覧を差し替える
        ReplaceTitleInList(
            GetOrCreateArticles(category),
            beforeTitle,
            afterTitle);

#if UNITY_EDITOR
        // エディタでは設定アセットを直接書き換える
        category.ReplaceArticleTitle(beforeTitle, afterTitle);
#else
        // ビルドでは修正前と修正後の組だけをJSONに保存する
        _correctionStore.Add(beforeTitle, afterTitle);
#endif
    }

    /// <summary>
    /// カテゴリの記事タイトル一覧を取得する。未作成なら設定アセットから作成する
    /// </summary>
    /// <param name="category">カテゴリ設定</param>
    /// <returns>記事タイトル一覧</returns>
    private List<string> GetOrCreateArticles(
        WikipediaCategorySettings category)
    {
        string categoryName = category.CategoryName ?? string.Empty;

        if (_articlesByCategory.TryGetValue(
            categoryName,
            out List<string> articles))
        {
            return articles;
        }

        articles = CreateArticles(category);

        _articlesByCategory.Add(categoryName, articles);

        return articles;
    }

    /// <summary>
    /// 設定アセットの記事一覧をコピーし、保存済みの修正を当てる
    /// </summary>
    /// <param name="category">カテゴリ設定</param>
    /// <returns>記事タイトル一覧</returns>
    private List<string> CreateArticles(
        WikipediaCategorySettings category)
    {
        List<string> articles = category.Articles != null
            ? new List<string>(category.Articles)
            : new List<string>();

#if !UNITY_EDITOR
        // 修正がなければ一覧をそのまま使う
        if (_correctionStore.Corrections.Count == 0)
        {
            return articles;
        }

        // 修正前のタイトルが一覧にあるかを素早く調べるための集合
        HashSet<string> titleSet =
            new HashSet<string>(articles, StringComparer.Ordinal);

        // 修正の組ごとに、該当するタイトルだけを差し替える
        foreach (KeyValuePair<string, string> correction
                 in _correctionStore.Corrections)
        {
            if (!titleSet.Contains(correction.Key))
            {
                continue;
            }

            ReplaceTitleInList(
                articles,
                correction.Key,
                correction.Value);

            titleSet.Remove(correction.Key);
            titleSet.Add(correction.Value);
        }
#endif

        return articles;
    }

    /// <summary>
    /// 一覧の記事タイトルを差し替える。正式なタイトルがすでにある場合は修正前のタイトルを削除する
    /// </summary>
    /// <param name="articles">記事タイトル一覧</param>
    /// <param name="beforeTitle">修正前の記事タイトル</param>
    /// <param name="afterTitle">修正後の記事タイトル</param>
    private static void ReplaceTitleInList(
        List<string> articles,
        string beforeTitle,
        string afterTitle)
    {
        int beforeIndex = articles.IndexOf(beforeTitle);

        if (beforeIndex < 0)
        {
            return;
        }

        // 同じカテゴリに正式なタイトルがある場合は重複させない
        if (articles.Contains(afterTitle))
        {
            articles.RemoveAt(beforeIndex);
        }
        else
        {
            articles[beforeIndex] = afterTitle;
        }
    }
}