using UnityEngine;

/// <summary>
/// Demo kiểm thử BattleGrid 3x3 đồng bộ với FormationGrid trong Unity Inspector.
/// </summary>
public class BattleGridDemo : MonoBehaviour
{
    [Header("── Cấu Hình Kiểm Thử ───────────────────────────────")]
    [SerializeField] private int testRows = 3;
    [SerializeField] private int testColumns = 3;

    private BattleGrid battleGrid;

    private void Start()
    {
        RunGridDemo();
    }

    [ContextMenu("Chạy Thử Nghiệm Lưới 3x3 (Run Demo)")]
    public void RunGridDemo()
    {
        battleGrid = new BattleGrid(testRows, testColumns);
        Debug.Log($"<color=#00FFAA><b>[BattleGridDemo]</b> Đã khởi tạo BattleGrid ({battleGrid.Rows} Hàng x {battleGrid.Columns} Cột).</color>");
        Debug.Log($"<color=#FFFF00>Lưới Chiến Đấu Rỗng:\n{battleGrid.GetAsciiGrid()}</color>");
    }

    private void OnGUI()
    {
        GUILayout.BeginArea(new Rect(10, 10, 320, 180), "BattleGrid 3x3 Demo", GUI.skin.window);
        GUILayout.Label($"Kích thước: {testRows} Hàng x {testColumns} Cột");
        GUILayout.Label("Hàng 0: Tiền Tuyến (Frontline)");
        GUILayout.Label("Hàng 1: Trung Tuyến (Midline)");
        GUILayout.Label("Hàng 2: Hậu Phương (Backline)");

        if (GUILayout.Button("In Sơ Đồ Lưới Ra Console"))
        {
            if (battleGrid == null) RunGridDemo();
            Debug.Log($"<color=#00FFAA>Sơ đồ hiện tại:\n{battleGrid.GetAsciiGrid()}</color>");
        }

        GUILayout.EndArea();
    }
}
