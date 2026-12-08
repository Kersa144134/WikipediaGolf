// ======================================================
// WikipediaCategoryCache.cs
// 作成者   : 高橋一翔
// 作成日時 : 2026-11-30
// 更新日時 : 2026-11-30
// ======================================================

using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Wikipediaカテゴリの記事一覧をキャッシュする
/// </summary>
public class WikipediaCategoryCache
{
    /// <summary>
    /// キャッシュファイル名
    /// </summary>
    private const string CACHE_FILE_NAME =
        "WikipediaCategoryCache.json";

    /// <summary>
    /// カテゴリ名前空間の接頭辞
    /// </summary>
    private const string CATEGORY_PREFIX = "Category:";

    /// <summary>
    /// カテゴリ名の区切り文字
    /// </summary>
    private const char CATEGORY_SEPARATOR = '_';

    /// <summary>
    /// 記事タイトルの節区切り文字
    /// </summary>
    private const char SECTION_SEPARATOR = '#';

    /// <summary>
    /// キャッシュデータの保存形式
    /// </summary>
    [Serializable]
    private class CacheData
    {
        /// <summary>
        /// カテゴリごとのキャッシュ一覧
        /// </summary>
        public List<CacheEntry> entries = new List<CacheEntry>();
    }

    /// <summary>
    /// カテゴリごとのキャッシュ情報
    /// </summary>
    [Serializable]
    private class CacheEntry
    {
        /// <summary>
        /// カテゴリ名
        /// </summary>
        public string categoryName;

        /// <summary>
        /// 収集した記事タイトル一覧
        /// </summary>
        public List<string> articles;
    }

    /// <summary>
    /// カテゴリごとの記事一覧
    /// </summary>
    private readonly Dictionary<string, List<string>> _cache =
        new Dictionary<string, List<string>>(
            StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// キャッシュファイルのパス
    /// </summary>
    private string CacheFilePath =>
        Path.Combine(
            Application.persistentDataPath,
            CACHE_FILE_NAME);

    /// <summary>
    /// キャッシュを読み込む
    /// </summary>
    public void Load()
    {
        _cache.Clear();

        if (!File.Exists(CacheFilePath))
        {
            return;
        }

        try
        {
            string json = File.ReadAllText(CacheFilePath);

            CacheData data =
                JsonUtility.FromJson<CacheData>(json);

            if (data?.entries == null)
            {
                return;
            }

            foreach (CacheEntry entry in data.entries)
            {
                if (entry == null ||
                    string.IsNullOrWhiteSpace(entry.categoryName) ||
                    entry.articles == null ||
                    entry.articles.Count == 0)
                {
                    continue;
                }

                string key = NormalizeCategoryName(
                    entry.categoryName);

                // 節を含まない記事だけ登録
                List<string> validArticles = entry.articles.FindAll(
                    article =>
                        !string.IsNullOrWhiteSpace(article) &&
                        !article.Contains(SECTION_SEPARATOR));

                if (validArticles.Count > 0)
                {
                    _cache[key] = validArticles;
                }
            }

            Debug.Log(
                $"カテゴリキャッシュを読み込みました: {_cache.Count}件");
        }
        catch (Exception exception)
        {
            Debug.LogWarning(
                $"カテゴリキャッシュの読み込みに失敗しました: {exception.Message}");

            _cache.Clear();
        }
    }

    /// <summary>
    /// キャッシュから記事一覧を取得する
    /// </summary>
    /// <param name="categoryName">カテゴリ名</param>
    /// <param name="articles">記事一覧</param>
    /// <returns>キャッシュが存在するか</returns>
    public bool TryGetArticles(
        string categoryName,
        out List<string> articles)
    {
        string key = NormalizeCategoryName(categoryName);

        if (_cache.TryGetValue(
            key,
            out List<string> cachedArticles))
        {
            articles = new List<string>(cachedArticles);
            return true;
        }

        articles = null;
        return false;
    }

    /// <summary>
    /// 記事一覧をキャッシュに登録する
    /// </summary>
    /// <param name="categoryName">カテゴリ名</param>
    /// <param name="articles">記事一覧</param>
    public void SetArticles(
        string categoryName,
        List<string> articles)
    {
        if (articles == null || articles.Count == 0)
        {
            return;
        }

        string key = NormalizeCategoryName(categoryName);

        List<string> validArticles = articles.FindAll(
            article =>
                !string.IsNullOrWhiteSpace(article) &&
                !article.Contains(SECTION_SEPARATOR));

        if (validArticles.Count == 0)
        {
            return;
        }

        _cache[key] = validArticles;

        Save();
    }

    /// <summary>
    /// キャッシュをJSONファイルに保存する
    /// </summary>
    private void Save()
    {
        try
        {
            CacheData data = new CacheData();

            foreach (KeyValuePair<string, List<string>> entry in _cache)
            {
                data.entries.Add(new CacheEntry
                {
                    categoryName = entry.Key,
                    articles = entry.Value
                });
            }

            string json = JsonUtility.ToJson(data, true);

            Directory.CreateDirectory(
                Application.persistentDataPath);

            File.WriteAllText(CacheFilePath, json);

            Debug.Log(
                $"カテゴリキャッシュを保存しました: {_cache.Count}件");
        }
        catch (Exception exception)
        {
            Debug.LogError(
                $"カテゴリキャッシュの保存に失敗しました: {exception.Message}");
        }
    }

    /// <summary>
    /// カテゴリ名をキャッシュ用のキーに正規化する
    /// </summary>
    /// <param name="categoryName">カテゴリ名</param>
    /// <returns>正規化したカテゴリ名</returns>
    private static string NormalizeCategoryName(
        string categoryName)
    {
        if (string.IsNullOrWhiteSpace(categoryName))
        {
            throw new ArgumentException(
                "カテゴリ名が指定されていません。",
                nameof(categoryName));
        }

        string normalizedName = categoryName.Trim()
            .Replace(CATEGORY_SEPARATOR, ' ');

        if (normalizedName.StartsWith(
            CATEGORY_PREFIX,
            StringComparison.OrdinalIgnoreCase))
        {
            normalizedName = normalizedName.Substring(
                CATEGORY_PREFIX.Length).Trim();
        }

        return normalizedName;
    }

    /// <summary>
    /// 指定カテゴリのキャッシュを削除する
    /// </summary>
    /// <param name="categoryName">削除対象のカテゴリ名</param>
    /// <returns>キャッシュを削除できたか</returns>
    public bool Remove(string categoryName)
    {
        if (string.IsNullOrWhiteSpace(categoryName))
        {
            return false;
        }

        string key = NormalizeCategoryName(categoryName);

        if (!_cache.Remove(key))
        {
            return false;
        }

        Save();

        return true;
    }

    /// <summary>
    /// キャッシュをすべてリセットする
    /// </summary>
    public void Clear()
    {
        _cache.Clear();

        try
        {
            if (File.Exists(CacheFilePath))
            {
                File.Delete(CacheFilePath);
            }

            Debug.Log("カテゴリキャッシュをリセットしました。");
        }
        catch (Exception exception)
        {
            Debug.LogError(
                $"カテゴリキャッシュのリセットに失敗しました: {exception.Message}");
        }
    }
}