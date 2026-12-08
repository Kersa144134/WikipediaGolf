// ======================================================
// ArticleHistoryController.cs
// 作成者   : 高橋一翔
// 作成日時 : 2026-11-27
// 更新日時 : 2026-12-01
// ======================================================

using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Wikipediaの記事遷移履歴を管理する
/// </summary>
public class ArticleHistoryController
{
    /// <summary>
    /// 現在の記事までの遷移履歴
    /// </summary>
    private readonly Stack<string> _currentHistory =
        new Stack<string>();

    /// <summary>
    /// 戻る操作で一時的に取り出した遷移履歴
    /// </summary>
    private readonly Stack<string> _forwardHistory =
        new Stack<string>();

    /// <summary>
    /// ゲーム全体の遷移履歴
    /// </summary>
    private readonly Stack<string> _gameHistory =
        new Stack<string>();

    /// <summary>
    /// 現在の記事タイトルを取得する
    /// </summary>
    private string _currentTitle =>
        _currentHistory.Count > 0
            ? _currentHistory.Peek()
            : string.Empty;

    /// <summary>
    /// 現在の記事から戻れるか取得する
    /// </summary>
    public bool CanGoBack =>
        _currentHistory.Count > 1;

    /// <summary>
    /// 現在の記事から進めるか取得する
    /// </summary>
    public bool CanGoForward =>
        _forwardHistory.Count > 0;

    /// <summary>
    /// 現在のルート履歴の最新5件を取得する
    /// </summary>
    public string RecentHistoryText =>
        GetRecentHistoryText();

    /// <summary>
    /// ゲーム全体の遷移履歴を取得する
    /// </summary>
    public string GameHistoryText =>
        GetGameHistoryText();

    /// <summary>
    /// 新しい記事タイトルを追加する
    /// </summary>
    /// <param name="title">記事タイトル</param>
    public void AddTitle(string title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return;
        }

        // 新しい記事への遷移時は進む履歴を破棄
        _forwardHistory.Clear();

        // 現在の遷移履歴に記事を追加
        _currentHistory.Push(title);

        // ゲーム全体の遷移履歴に記事を追加
        _gameHistory.Push(title);
    }

    /// <summary>
    /// 戻り先の記事タイトルを取得する
    /// </summary>
    /// <param name="title">戻り先の記事タイトル</param>
    /// <returns>戻ることができる場合はtrue</returns>
    public bool TryGetPreviousTitle(out string title)
    {
        title = string.Empty;

        if (!CanGoBack)
        {
            return false;
        }

        // 現在の記事より1つ前の記事を取得
        string[] history = _currentHistory.ToArray();
        title = history[1];

        return !string.IsNullOrWhiteSpace(title);
    }

    /// <summary>
    /// 進み先の記事タイトルを取得する
    /// </summary>
    /// <param name="title">進み先の記事タイトル</param>
    /// <returns>進むことができる場合はtrue</returns>
    public bool TryGetNextTitle(out string title)
    {
        title = string.Empty;

        if (!CanGoForward)
        {
            return false;
        }

        // 一時履歴の先頭から進み先を取得
        title = _forwardHistory.Peek();

        return !string.IsNullOrWhiteSpace(title);
    }

    /// <summary>
    /// 現在の記事から前の記事へ戻る
    /// </summary>
    /// <returns>戻ることができたか</returns>
    public bool GoBack()
    {
        if (!CanGoBack)
        {
            return false;
        }

        // 現在の記事を一時履歴へ移動
        _forwardHistory.Push(_currentHistory.Pop());

        // 戻った先の記事をゲーム全体の履歴に記録
        _gameHistory.Push(_currentTitle);

        return true;
    }

    /// <summary>
    /// 一時履歴から次の記事へ進む
    /// </summary>
    /// <returns>進むことができたか</returns>
    public bool GoForward()
    {
        if (!CanGoForward)
        {
            return false;
        }

        // 一時履歴から現在の履歴へ記事を戻す
        _currentHistory.Push(_forwardHistory.Pop());

        // 進んだ先の記事をゲーム全体の履歴に記録
        _gameHistory.Push(_currentTitle);

        return true;
    }

    /// <summary>
    /// 現在のルート履歴から最新5件を取得する
    /// </summary>
    /// <param name="separator">記事タイトルの区切り文字</param>
    /// <returns>最新5件のルート履歴</returns>
    public string GetRecentHistoryText(string separator = " → ")
    {
        string[] titles = _currentHistory.ToArray();

        int count = Mathf.Min(titles.Length, 5);
        string[] recentTitles = new string[count];

        // Stackの先頭から最新5件を取得
        for (int i = 0; i < count; i++)
        {
            recentTitles[count - i - 1] = titles[i];
        }

        return string.Join(separator, recentTitles);
    }

    /// <summary>
    /// ゲーム全体の遷移履歴を取得する
    /// </summary>
    /// <param name="separator">記事タイトルの区切り文字</param>
    /// <returns>古い順に並んだゲーム全体の遷移履歴</returns>
    public string GetGameHistoryText(string separator = " → ")
    {
        string[] history = _gameHistory.ToArray();

        // 古い順に並べ替え
        System.Array.Reverse(history);

        return string.Join(separator, history);
    }
}