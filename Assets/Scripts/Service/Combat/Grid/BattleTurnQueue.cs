using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

/// <summary>
/// [Service/Model] Quản lý Hàng Đợi Lượt Đánh theo từng Hiệp Đấu (Round-Based Speed System):
/// <para>
/// <b>Cơ Chế Hoạt Động:</b>
/// <list type="bullet">
///   <item><b>Đầu mỗi Round</b>: Quét toàn bộ Hero còn sống trên sân và <b>sắp xếp theo Tốc độ (Speed) giảm dần</b> (Tướng nhanh nhất đánh trước).</item>
///   <item><b>Trong Round</b>: Lần lượt từng tướng trong danh sách thực hiện lượt đánh.</item>
///   <item><b>Khi toàn bộ tướng đã đánh xong 1 lượt</b>: Tự động kết thúc Round và bước sang <b>Round mới</b> (sắp xếp lại Speed).</item>
///   <item><b>KÉO LƯỢT ĐỒNG ĐỘI (Action Advance / Pull Turn)</b>: Kéo đồng đội lên đi ngay lượt tiếp theo hoặc đẩy lên N bậc trong hàng đợi.</item>
///   <item><b>LÙI LƯỢT KẺ ĐỊCH (Action Delay)</b>: Đẩy lùi đối thủ xuống cuối hàng đợi của Round.</item>
///   <item><b>TUYỆT KỸ NGẮT LƯỢT (Ultimate Interruption)</b>: Tướng đầy 100 Nộ có thể chen ngang xả chiêu bất kỳ lúc nào.</item>
/// </list>
/// </para>
/// </summary>
public class BattleTurnQueue
{
    private readonly List<HeroCombatController> currentRoundOrder = new List<HeroCombatController>();
    private readonly List<HeroCombatController> remainingTurns = new List<HeroCombatController>();
    private readonly Queue<HeroCombatController> ultimateInterruptQueue = new Queue<HeroCombatController>();

    public int CurrentRoundNumber { get; private set; } = 0;
    public int CurrentTurnInRound { get; private set; } = 0;
    public int TotalUnitsInRound => currentRoundOrder.Count;
    public int RemainingTurnsInRound => remainingTurns.Count;

    public bool IsRoundFinished => remainingTurns.Count == 0 && ultimateInterruptQueue.Count == 0;

    // Events
    public event Action<int> OnRoundStarted;
    public event Action<int> OnRoundEnded;
    public event Action OnQueueUpdated;

    // ── 1. KHỞI TẠO & BẮT ĐẦU ROUND MỚI ─────────────────────────────────────

    /// <summary>
    /// Khởi tạo trận đấu và bắt đầu Round 1.
    /// </summary>
    public void Initialize(List<HeroCombatController> allHeroes)
    {
        CurrentRoundNumber = 0;
        ultimateInterruptQueue.Clear();
        StartNewRound(allHeroes);
    }

    /// <summary>
    /// Bắt đầu một Round mới: Quét toàn bộ tướng còn sống và sắp xếp theo Speed giảm dần.
    /// </summary>
    public void StartNewRound(List<HeroCombatController> allHeroes)
    {
        if (CurrentRoundNumber > 0)
        {
            OnRoundEnded?.Invoke(CurrentRoundNumber);
        }

        CurrentRoundNumber++;
        CurrentTurnInRound = 0;

        currentRoundOrder.Clear();
        remainingTurns.Clear();

        if (allHeroes == null) return;

        // 1. Lọc các tướng còn sống
        var aliveHeroes = allHeroes.Where(h => h != null && !h.IsDead).ToList();

        // 2. Sắp xếp theo Tốc Độ (Speed) giảm dần (Tướng nhanh nhất đứng đầu)
        aliveHeroes.Sort((a, b) =>
        {
            float speedA = GetHeroSpeed(a);
            float speedB = GetHeroSpeed(b);
            int comp = speedB.CompareTo(speedA); // Giảm dần
            if (comp != 0) return comp;

            return string.Compare(a.name, b.name, StringComparison.Ordinal);
        });

        // 3. Nạp vào hàng đợi lượt của Round hiện tại
        currentRoundOrder.AddRange(aliveHeroes);
        remainingTurns.AddRange(aliveHeroes);

        OnRoundStarted?.Invoke(CurrentRoundNumber);
        OnQueueUpdated?.Invoke();
    }

    // ── 2. LẤY TƯỚNG ĐƯỢC ĐI LƯỢT TIẾP THEO (NEXT TURN) ─────────────────────

    /// <summary>
    /// Lấy Tướng tiếp theo được đi lượt.
    /// Nếu tất cả tướng trong Round đã đánh hết -> tự động bắt đầu Round mới!
    /// </summary>
    public HeroCombatController GetNextTurnHero(List<HeroCombatController> allHeroes)
    {
        // Bước 1: Ưu tiên giải quyết hàng đợi Tuyệt Kỹ chen ngang (Ultimate)
        while (ultimateInterruptQueue.Count > 0)
        {
            var ultHero = ultimateInterruptQueue.Dequeue();
            if (ultHero != null && !ultHero.IsDead)
            {
                OnQueueUpdated?.Invoke();
                return ultHero;
            }
        }

        // Bước 2: Dọn dẹp tướng đã tử trận khỏi hàng đợi lượt
        CleanDeadEntries();

        // Bước 3: Nếu đã hết lượt trong Round hiện tại -> Chuyển sang Round mới
        if (remainingTurns.Count == 0)
        {
            StartNewRound(allHeroes);
            CleanDeadEntries();

            if (remainingTurns.Count == 0) return null; // Trận đấu kết thúc (không còn ai sống)
        }

        // Bước 4: Lấy tướng đầu tiên trong hàng đợi của Round
        HeroCombatController nextHero = remainingTurns[0];
        remainingTurns.RemoveAt(0);
        CurrentTurnInRound++;

        OnQueueUpdated?.Invoke();
        return nextHero;
    }

    // ── 3. CƠ CHẾ KÉO LƯỢT & LÙI LƯỢT (ACTION MANIPULATION) ──────────────────

    /// <summary>
    /// KÉO LƯỢT TỨC THÌ (100% Action Advance - Ví dụ: Kỹ năng của Bronya / Sparkle):
    /// Đưa đồng đội được chọn lên ngay vị trí ĐẦU TIÊN của hàng đợi để hành động ngay lượt tiếp theo!
    /// </summary>
    public bool PullHeroToNext(HeroCombatController targetHero)
    {
        if (targetHero == null || targetHero.IsDead) return false;

        // Nếu tướng đang chờ trong hàng đợi -> nhấc lên đầu
        if (remainingTurns.Contains(targetHero))
        {
            remainingTurns.Remove(targetHero);
            remainingTurns.Insert(0, targetHero);
        }
        else
        {
            // Nếu tướng đã đánh xong trong Round này -> Thưởng thêm 1 lượt phụ ngay lập tức
            remainingTurns.Insert(0, targetHero);
        }

        OnQueueUpdated?.Invoke();
        return true;
    }

    /// <summary>
    /// ĐẨY LƯỢT TIẾN LÊN N BẬC (Ví dụ: Đẩy lượt lên 2 bậc trong hàng đợi hiện tại).
    /// </summary>
    public bool AdvanceHeroSteps(HeroCombatController targetHero, int steps = 1)
    {
        if (targetHero == null || targetHero.IsDead || steps <= 0) return false;

        int currentIndex = remainingTurns.IndexOf(targetHero);
        if (currentIndex <= 0) return false; // Đã ở đầu hàng đợi hoặc không có trong hàng đợi

        int newIndex = Mathf.Max(0, currentIndex - steps);
        remainingTurns.RemoveAt(currentIndex);
        remainingTurns.Insert(newIndex, targetHero);

        OnQueueUpdated?.Invoke();
        return true;
    }

    /// <summary>
    /// LÙI LƯỢT / ĐẨY XUỐNG CUỐI ROUND (Ví dụ: Kỹ năng Làm Chậm / Đẩy Lùi của kẻ địch):
    /// Đưa mục tiêu xuống vị trí CUỐI CÙNG của hàng đợi Round hiện tại.
    /// </summary>
    public bool DelayHeroToEnd(HeroCombatController targetHero)
    {
        if (targetHero == null || targetHero.IsDead) return false;

        int currentIndex = remainingTurns.IndexOf(targetHero);
        if (currentIndex < 0) return false;

        remainingTurns.RemoveAt(currentIndex);
        remainingTurns.Add(targetHero); // Đẩy xuống cuối

        OnQueueUpdated?.Invoke();
        return true;
    }

    /// <summary>
    /// THƯỞNG THÊM LƯỢT HÀNH ĐỘNG (Extra Turn - Ví dụ: Seele sau khi hạ gục quái):
    /// </summary>
    public void GrantExtraTurn(HeroCombatController hero)
    {
        if (hero != null && !hero.IsDead)
        {
            remainingTurns.Insert(0, hero);
            OnQueueUpdated?.Invoke();
        }
    }

    // ── 4. TUYỆT KỸ NGẮT LƯỢT (ULTIMATE INTERRUPTION) ────────────────────────

    /// <summary>
    /// Chen ngang Tuyệt Kỹ lên đầu hàng đợi ngay lập tức (không tính vào lượt thường của Round).
    /// </summary>
    public void EnqueueUltimate(HeroCombatController hero)
    {
        if (hero != null && !hero.IsDead && !ultimateInterruptQueue.Contains(hero))
        {
            ultimateInterruptQueue.Enqueue(hero);
            OnQueueUpdated?.Invoke();
        }
    }

    // ── 5. DỰ BÁO LƯỢT ĐI TRONG ROUND ────────────────────────────────────────

    public List<HeroCombatController> GetCurrentRoundOrder()
    {
        return new List<HeroCombatController>(currentRoundOrder);
    }

    public List<HeroCombatController> GetRemainingTurnsInRound()
    {
        return remainingTurns.Where(h => h != null && !h.IsDead).ToList();
    }

    // ── 6. XUẤT THỨ TỰ LƯỢT RA CONSOLE (ASCII ACTION BAR) ────────────────────

    public string GetActionBarAscii()
    {
        var remaining = GetRemainingTurnsInRound();
        StringBuilder sb = new StringBuilder();

        sb.Append($"⚡ [ROUND #{CurrentRoundNumber}] (Lượt {CurrentTurnInRound}/{TotalUnitsInRound}): ");

        if (ultimateInterruptQueue.Count > 0)
        {
            var ultNames = ultimateInterruptQueue.Select(u => $"🔥[ULT: {u.name}]");
            sb.Append(string.Join(" ➔ ", ultNames)).Append(" ➔ ");
        }

        if (remaining.Count == 0)
        {
            sb.Append("(Tất cả tướng đã đánh xong -> Sẵn sàng sang Round mới!)");
        }
        else
        {
            var nodes = remaining.Select((h, idx) =>
            {
                float spd = GetHeroSpeed(h);
                return $"({idx + 1}. {h.name} | Spd:{spd:F0})";
            });
            sb.Append(string.Join(" ➔ ", nodes));
        }

        return sb.ToString();
    }

    // ── HELPER PRIVATES ──────────────────────────────────────────────────────

    private void CleanDeadEntries()
    {
        remainingTurns.RemoveAll(h => h == null || h.IsDead);
    }

    private static float GetHeroSpeed(HeroCombatController hero)
    {
        if (hero == null || hero.RuntimeStats == null) return 100f;
        return Mathf.Max(1f, hero.RuntimeStats.Speed);
    }
}
