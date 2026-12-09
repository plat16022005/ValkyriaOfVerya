using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Model / ScriptableObject] Một phân đoạn hội thoại cốt truyện độc lập.
/// Có thể đặt ở bất kỳ đâu (gán trực tiếp qua Inspector) hoặc trong <c>Assets/Resources/Dialogue/</c> để gọi qua <c>DialogueController.PlayById</c>.
/// </summary>
[CreateAssetMenu(fileName = "NewDialogue", menuName = "Valkyria/Dialogue/Dialogue Sequence")]
public class DialogueSequenceSO : ScriptableObject
{
    [Header("── Định Danh ────────────────────────────────────")]
    public string DialogueId = "";
    public string DisplayTitle = "";

    [Tooltip("Cho phép người chơi bấm nút Bỏ qua toàn bộ đoạn thoại")]
    public bool AllowSkip = true;

    [Header("── Danh Sách Câu Thoại ──────────────────────────")]
    public List<DialogueLineData> Lines = new List<DialogueLineData>();
}
