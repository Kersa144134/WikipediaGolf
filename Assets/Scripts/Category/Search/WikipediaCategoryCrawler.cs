// ======================================================
// WikipediaCategoryCrawler.cs
// 作成者   : 高橋一翔
// 作成日時 : 2026-11-30
// 更新日時 : 2026-12-17
// ======================================================

using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

/// <summary>
/// Wikipediaのカテゴリを再帰的に探索する
/// </summary>
public class WikipediaCategoryCrawler
{
    /// <summary>
    /// 通常記事の名前空間ID
    /// </summary>
    private const int ARTICLE_NAMESPACE_ID = 0;

    /// <summary>
    /// カテゴリの名前空間ID
    /// </summary>
    private const int CATEGORY_NAMESPACE_ID = 14;

    /// <summary>
    /// カテゴリ名前空間の接頭辞
    /// </summary>
    private const string CATEGORY_PREFIX = "Category:";

    /// <summary>
    /// 記事タイトルの節区切り文字
    /// </summary>
    private const char SECTION_SEPARATOR = '#';

    /// <summary>
    /// カテゴリ検索クライアント
    /// </summary>
    private readonly WikipediaCategorySearchClient _searchClient;

    /// <summary>
    /// コンストラクタ
    /// </summary>
    public WikipediaCategoryCrawler()
    {
        _searchClient = new WikipediaCategorySearchClient();
    }

    /// <summary>
    /// カテゴリ内の記事を収集する
    /// </summary>
    /// <param name="categoryName">探索対象カテゴリ</param>
    /// <param name="cancellationToken">キャンセルトークン</param>
    /// <param name="onArticleCollected">記事収集時のコールバック</param>
    /// <param name="excludedSubCategories">探索対象から除外するサブカテゴリ</param>
    /// <param name="excludedArticles">収集対象から除外する記事タイトル（空白区切り）</param>
    /// <param name="shouldExcludeAllSubCategories">サブカテゴリをすべて除外し、指定カテゴリ直下の記事だけを収集するか</param>
    /// <returns>収集した記事タイトル一覧</returns>
    public async UniTask<List<string>> GetArticlesAsync(
        string categoryName,
        CancellationToken cancellationToken,
        Action<int> onArticleCollected = null,
        IEnumerable<string> excludedSubCategories = null,
        ISet<string> excludedArticles = null,
        bool shouldExcludeAllSubCategories = false)
    {
        // 探索対象カテゴリを保持
        Stack<string> categoryStack = new Stack<string>();

        // 探索済みカテゴリを保持
        HashSet<string> searchedCategories =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // 重複記事を防止
        HashSet<string> articles =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // 除外対象カテゴリを保持
        HashSet<string> excludedCategories =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (excludedSubCategories != null)
        {
            foreach (string excludedCategory in excludedSubCategories)
            {
                if (string.IsNullOrWhiteSpace(excludedCategory))
                {
                    continue;
                }

                excludedCategories.Add(
                    NormalizeCategoryTitle(excludedCategory));
            }
        }

        // 初期カテゴリを追加
        categoryStack.Push(NormalizeCategoryTitle(categoryName));

        // カテゴリが残っている間は探索
        while (categoryStack.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();

            string currentCategory = categoryStack.Pop();

            // 探索済みカテゴリはスキップ
            if (!searchedCategories.Add(currentCategory))
            {
                continue;
            }

            string continuation = null;

            // カテゴリ内の全ページを取得
            do
            {
                cancellationToken.ThrowIfCancellationRequested();

                CategoryMembersApiResponse response =
                    await _searchClient.GetCategoryMembersAsync(
                        currentCategory,
                        continuation,
                        cancellationToken);

                if (response?.query?.categorymembers == null)
                {
                    throw new InvalidOperationException(
                        $"カテゴリ情報を取得できませんでした: {currentCategory}");
                }

                foreach (CategoryMember member
                         in response.query.categorymembers)
                {
                    if (member == null ||
                        string.IsNullOrWhiteSpace(member.title))
                    {
                        continue;
                    }

                    // 通常記事を収集
                    if (member.ns == ARTICLE_NAMESPACE_ID)
                    {
                        // 節を含む記事タイトルは除外
                        if (member.title.Contains(SECTION_SEPARATOR))
                        {
                            continue;
                        }

                        // 除外対象の記事は収集しない
                        if (excludedArticles != null &&
                            excludedArticles.Contains(member.title))
                        {
                            continue;
                        }

                        // 未収集の記事だけ追加
                        if (articles.Add(member.title))
                        {
                            // 記事収集数を通知
                            onArticleCollected?.Invoke(articles.Count);
                        }
                    }
                    // サブカテゴリを探索対象に追加
                    else if (member.ns == CATEGORY_NAMESPACE_ID)
                    {
                        // サブカテゴリをすべて除外する場合は探索しない
                        if (shouldExcludeAllSubCategories)
                        {
                            continue;
                        }

                        string subCategory =
                            NormalizeCategoryTitle(member.title);

                        // 除外対象のサブカテゴリは探索しない
                        if (excludedCategories.Contains(subCategory))
                        {
                            continue;
                        }

                        if (!searchedCategories.Contains(subCategory))
                        {
                            categoryStack.Push(subCategory);
                        }
                    }
                }

                // 次ページ取得用トークン
                continuation =
                    response.@continue?.cmcontinue;

            } while (!string.IsNullOrEmpty(continuation));
        }

        // 収集した記事一覧を返す
        return new List<string>(articles);
    }

    /// <summary>
    /// カテゴリタイトルを正規化する
    /// </summary>
    /// <param name="categoryTitle">カテゴリタイトル</param>
    /// <returns>正規化したカテゴリタイトル</returns>
    private static string NormalizeCategoryTitle(
        string categoryTitle)
    {
        string normalizedTitle = categoryTitle.Trim();

        if (normalizedTitle.StartsWith(
            CATEGORY_PREFIX,
            StringComparison.OrdinalIgnoreCase))
        {
            return CATEGORY_PREFIX +
                   normalizedTitle.Substring(CATEGORY_PREFIX.Length).Trim();
        }

        return CATEGORY_PREFIX + normalizedTitle;
    }
}