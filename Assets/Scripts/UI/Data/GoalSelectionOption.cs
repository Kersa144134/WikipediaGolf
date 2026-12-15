// ======================================================
// GoalSelectionOption.cs
// 作成者   : 高橋一翔
// 作成日時 : 2026-12-15
// 更新日時 : 2026-12-15
// ======================================================

/// <summary>
/// ゴール選択UIの選択肢1件分の情報
/// </summary>
internal readonly struct GoalSelectionOption
{
    /// <summary>
    /// ゴールの決定方法
    /// </summary>
    public GoalUrlProvider.GoalSelectionMode Mode { get; }

    /// <summary>
    /// 決定方法ごとの設定配列のインデックス
    /// </summary>
    public int Index { get; }

    /// <summary>
    /// UIに表示する名前
    /// </summary>
    public string Label { get; }

    /// <summary>
    /// コンストラクタ
    /// </summary>
    /// <param name="mode">ゴールの決定方法</param>
    /// <param name="index">決定方法ごとの設定配列のインデックス</param>
    /// <param name="label">UIに表示する名前</param>
    public GoalSelectionOption(
        GoalUrlProvider.GoalSelectionMode mode,
        int index,
        string label)
    {
        Mode = mode;
        Index = index;
        Label = label;
    }
}