// ======================================================
// StatusIconData.cs
// 作成者   : 高橋一翔
// 作成日時 : 2026-11-27
// 更新日時 : 2026-11-27
// ======================================================

using UnityEngine;

/// <summary>
/// ゲーム状態に応じたアイコン画像とスケールを管理する
/// </summary>
[System.Serializable]
public struct StatusIconData
{
    /// <summary>
    /// アイコン画像
    /// </summary>
    [Tooltip("アイコン画像")]
    public Sprite Icon;

    /// <summary>
    /// アイコンのスケール
    /// </summary>
    [Tooltip("アイコンのスケール")]
    public Vector3 Scale;
}