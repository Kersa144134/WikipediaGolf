// ======================================================
// WikipediaCategorySettings.cs
// 作成者   : 高橋一翔
// 作成日時 : 2026-11-30
// 更新日時 : 2026-11-30
// ======================================================

using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Wikipediaカテゴリの探索設定を管理する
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
    /// 検索対象から除外するサブカテゴリ
    /// </summary>
    [Tooltip("探索しないサブカテゴリ名を指定")]
    [SerializeField]
    private List<string> _excludedSubCategories =
        new List<string>();

    /// <summary>
    /// 検索対象のカテゴリ名
    /// </summary>
    public string CategoryName => _categoryName;

    /// <summary>
    /// 除外するサブカテゴリ一覧
    /// </summary>
    public IReadOnlyList<string> ExcludedSubCategories =>
        _excludedSubCategories;
}