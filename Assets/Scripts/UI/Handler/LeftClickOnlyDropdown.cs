// ======================================================
// LeftClickOnlyDropdown.cs
// 作成者   : 高橋一翔
// 作成日時 : 2026-12-15
// 更新日時 : 2026-12-15
// ======================================================

using UnityEngine.EventSystems;
using TMPro;

/// <summary>
/// 左クリックでのみ一覧を開くドロップダウン
/// </summary>
internal class LeftClickOnlyDropdown : TMP_Dropdown
{
    /// <summary>
    /// クリックされたときに一覧を開く
    /// </summary>
    /// <param name="eventData">クリックのイベント情報</param>
    public override void OnPointerClick(PointerEventData eventData)
    {
        // 右クリックはゴールの再抽選に使うため、左クリック以外では開かない
        if (eventData.button != PointerEventData.InputButton.Left)
        {
            return;
        }

        base.OnPointerClick(eventData);
    }
}