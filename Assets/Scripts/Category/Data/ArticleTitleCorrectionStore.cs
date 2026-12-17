// ======================================================
// ArticleTitleCorrectionStore.cs
// 作成者   : 高橋一翔
// 作成日時 : 2026-12-17
// 更新日時 : 2026-12-17
// ======================================================

using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// 記事タイトルの修正内容（修正前と修正後の組）をJSONファイルで保存する
/// ビルドではScriptableObjectに書き戻せないため、次回起動時に修正を当て直すために使う
/// </summary>
internal class ArticleTitleCorrectionStore
{
    /// <summary>
    /// JSONに保存する記事タイトルの修正内容
    /// </summary>
    [Serializable]
    private class CorrectionEntry
    {
        /// <summary>
        /// 修正前の記事タイトル
        /// </summary>
        public string before;

        /// <summary>
        /// 修正後の記事タイトル
        /// </summary>
        public string after;
    }

    /// <summary>
    /// JSONファイルの内容
    /// </summary>
    [Serializable]
    private class CorrectionFileData
    {
        /// <summary>
        /// 記事タイトルの修正内容一覧
        /// </summary>
        public List<CorrectionEntry> corrections =
            new List<CorrectionEntry>();
    }

    /// <summary>
    /// 修正前の記事タイトルから修正後の記事タイトルへの対応
    /// </summary>
    private readonly Dictionary<string, string> _corrections =
        new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>
    /// 保存先のファイルパス
    /// </summary>
    private readonly string _filePath;

    /// <summary>
    /// 保存先のファイル名
    /// </summary>
    private const string FILE_NAME = "ArticleTitleCorrections.json";

    /// <summary>
    /// 修正前の記事タイトルから修正後の記事タイトルへの対応
    /// </summary>
    internal IReadOnlyDictionary<string, string> Corrections =>
        _corrections;

    /// <summary>
    /// コンストラクタ
    /// </summary>
    internal ArticleTitleCorrectionStore()
    {
        _filePath = Path.Combine(
            Application.persistentDataPath,
            FILE_NAME);
    }

    /// <summary>
    /// 保存済みの修正内容を読み込む
    /// </summary>
    internal void Load()
    {
        _corrections.Clear();

        if (!File.Exists(_filePath))
        {
            return;
        }

        CorrectionFileData fileData;

        try
        {
            fileData = JsonUtility.FromJson<CorrectionFileData>(
                File.ReadAllText(_filePath));
        }
        catch (Exception exception)
        {
            // 壊れたファイルでもゲームは続けられるため、修正なしとして扱う
            Debug.LogWarning(
                $"記事タイトルの修正内容を読み込めませんでした: {_filePath}\n{exception}");

            return;
        }

        if (fileData?.corrections == null)
        {
            return;
        }

        foreach (CorrectionEntry entry in fileData.corrections)
        {
            if (entry == null ||
                string.IsNullOrWhiteSpace(entry.before) ||
                string.IsNullOrWhiteSpace(entry.after) ||
                entry.before == entry.after)
            {
                continue;
            }

            _corrections[entry.before] = entry.after;
        }
    }

    /// <summary>
    /// 記事タイトルの修正内容を追加して保存する
    /// </summary>
    /// <param name="beforeTitle">修正前の記事タイトル</param>
    /// <param name="afterTitle">修正後の記事タイトル</param>
    internal void Add(
        string beforeTitle,
        string afterTitle)
    {
        if (string.IsNullOrWhiteSpace(beforeTitle) ||
            string.IsNullOrWhiteSpace(afterTitle) ||
            beforeTitle == afterTitle)
        {
            return;
        }

        // 以前の修正先が今回の修正前タイトルになっている組を探す
        List<string> chainedTitles = new List<string>();

        foreach (KeyValuePair<string, string> correction in _corrections)
        {
            if (correction.Value == beforeTitle)
            {
                chainedTitles.Add(correction.Key);
            }
        }

        // 修正が連鎖しないよう、以前の組も最新の修正先に向け直す
        foreach (string chainedTitle in chainedTitles)
        {
            if (chainedTitle == afterTitle)
            {
                _corrections.Remove(chainedTitle);
            }
            else
            {
                _corrections[chainedTitle] = afterTitle;
            }
        }

        _corrections[beforeTitle] = afterTitle;

        Save();
    }

    /// <summary>
    /// 修正内容をJSONファイルに保存する
    /// </summary>
    private void Save()
    {
        CorrectionFileData fileData = new CorrectionFileData();

        foreach (KeyValuePair<string, string> correction in _corrections)
        {
            fileData.corrections.Add(
                new CorrectionEntry
                {
                    before = correction.Key,
                    after = correction.Value
                });
        }

        try
        {
            File.WriteAllText(
                _filePath,
                JsonUtility.ToJson(fileData, true));
        }
        catch (IOException exception)
        {
            // 保存に失敗しても今回のプレイ中は修正済みの一覧を使えるため、警告だけ出す
            Debug.LogWarning(
                $"記事タイトルの修正内容を保存できませんでした: {_filePath}\n{exception}");
        }
        catch (UnauthorizedAccessException exception)
        {
            Debug.LogWarning(
                $"記事タイトルの修正内容を保存できませんでした: {_filePath}\n{exception}");
        }
    }
}