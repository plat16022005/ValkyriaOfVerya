using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using Firebase.Firestore;
using Firebase.Extensions;

/// <summary>
/// [Singleton / Manager] Quản lý và lưu trữ toàn bộ dữ liệu người chơi trong phiên chơi hiện tại.
/// Dựa theo Firestore Server Rules (firestore.server.rules) và Kiến trúc Master-Shard (Docs/Firebase_Architecture_Blueprint.md):
/// Lưu trữ toàn bộ 6 Document dưới subcollection: Users/{userId}/UserData/
/// 1. Profile   : Hồ sơ nhân vật (InGameName, Level, Exp, AvatarId, FrameId,...)
/// 2. Wallet    : Tiền tệ & Thể lực (Gold, Gems, Energy, MaxEnergy,...)
/// 3. Heroes    : Toàn bộ danh sách Tướng sở hữu và chỉ số
/// 4. Formation : Thiết lập đội hình bàn cờ 3x3 (Team 1, 2, 3)
/// 5. Inventory : Túi đồ vật phẩm có thể cộng dồn (Vé gacha, sách exp,...)
/// 6. Progress  : Tiến trình vượt ải PVE & Sao tích lũy
/// </summary>
public class PlayerDataManager : MonoBehaviour
{
    private static PlayerDataManager instance;
    public static PlayerDataManager Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindAnyObjectByType<PlayerDataManager>();
                if (instance == null && Application.isPlaying)
                {
                    GameObject go = new GameObject("[PlayerDataManager]");
                    instance = go.AddComponent<PlayerDataManager>();
                    DontDestroyOnLoad(go);
                }
            }
            return instance;
        }
    }

    // =========================================================================
    // DỮ LIỆU CÁC DOCUMENT (Mỗi Document tương ứng một Model Class độc lập)
    // =========================================================================

    /// <summary>Document: UserData/Profile</summary>
    public PlayerProfileDocument Profile { get; private set; } = new PlayerProfileDocument();

    /// <summary>Document: UserData/Wallet</summary>
    public PlayerWalletDocument Wallet { get; private set; } = new PlayerWalletDocument();

    /// <summary>Document: UserData/Heroes</summary>
    public PlayerHeroesDocument Heroes { get; private set; } = new PlayerHeroesDocument();

    /// <summary>Document: UserData/Formation</summary>
    public PlayerFormationDocument Formation { get; private set; } = new PlayerFormationDocument();

    /// <summary>Document: UserData/Inventory</summary>
    public PlayerInventoryDocument Inventory { get; private set; } = new PlayerInventoryDocument();

    /// <summary>Document: UserData/Progress</summary>
    public PlayerProgressDocument Progress { get; private set; } = new PlayerProgressDocument();

    /// <summary>Document: UserData/Equipments</summary>
    public PlayerEquipmentsDocument Equipments { get; private set; } = new PlayerEquipmentsDocument();

    /// <summary>Đã tải xong toàn bộ dữ liệu người chơi hay chưa</summary>
    public bool IsDataLoaded { get; private set; } = false;

    /// <summary>ID của người chơi hiện tại</summary>
    public string CurrentUserId { get; private set; } = "";

    // =========================================================================
    // SỰ KIỆN LẮNG NGHE THAY ĐỔI DỮ LIỆU (Observer Events cho UI & Gameplay)
    // =========================================================================
    public event Action OnAllDataLoaded;
    public event Action<PlayerProfileDocument> OnProfileUpdated;
    public event Action<PlayerWalletDocument> OnWalletUpdated;
    public event Action<PlayerHeroesDocument> OnHeroesUpdated;
    public event Action<PlayerFormationDocument> OnFormationUpdated;
    public event Action<PlayerInventoryDocument> OnInventoryUpdated;
    public event Action<PlayerProgressDocument> OnProgressUpdated;
    public event Action<PlayerEquipmentsDocument> OnEquipmentsUpdated;

    // Realtime listeners
    private readonly List<ListenerRegistration> activeListeners = new List<ListenerRegistration>();

    // =========================================================================
    // DEBUG VIEW: Hiển thị dữ liệu lên Inspector (CHỈ ĐỌC - sửa trên Inspector không ảnh hưởng dữ liệu thật)
    // =========================================================================
#if UNITY_EDITOR
    [Serializable]
    public class DebugEntry
    {
        public string Key;
        public string Value;
    }

    [Serializable]
    public class DebugView
    {
        [Header("Trạng thái")]
        public bool IsDataLoaded;
        public string UserId;

        [Header("Profile")]
        public string InGameName;
        public int Level;
        public int Exp;
        public string AvatarId;
        public string FrameId;
        public long TotalCombatPower;

        [Header("Wallet")]
        public long Gold;
        public string FormattedGold;
        public int Gems;
        public string FormattedGems;
        public int Energy;
        public int MaxEnergy;

        [Header("Progress")]
        public string MaxStage;
        public int ActiveTeamIndex;

        [Header("Heroes / Formation / Inventory / Equipments")]
        public List<DebugEntry> Heroes = new List<DebugEntry>();
        public List<DebugEntry> ActiveTeam = new List<DebugEntry>();
        public List<DebugEntry> Inventory = new List<DebugEntry>();
        public List<DebugEntry> Equipments = new List<DebugEntry>();
    }

    [Header("── DEBUG (Read-only, chỉ có trong Editor) ──")]
    [SerializeField] private DebugView debugView = new DebugView();
#endif

    /// <summary>Đồng bộ dữ liệu hiện tại sang khối debug để xem trên Inspector (no-op khi build).</summary>
    [System.Diagnostics.Conditional("UNITY_EDITOR")]
    private void RefreshDebugView()
    {
#if UNITY_EDITOR
        var d = debugView;
        d.IsDataLoaded = IsDataLoaded;
        d.UserId = CurrentUserId;

        if (Profile != null)
        {
            d.InGameName = Profile.InGameName;
            d.Level = Profile.Level;
            d.Exp = Profile.Exp;
            d.AvatarId = Profile.AvatarId;
            d.FrameId = Profile.FrameId;
            d.TotalCombatPower = Profile.TotalCombatPower;
        }

        if (Wallet != null)
        {
            d.Gold = Wallet.Gold;
            d.FormattedGold = Wallet.FormattedGold;
            d.Gems = Wallet.Gems;
            d.FormattedGems = Wallet.FormattedGems;
            d.Energy = Wallet.Energy;
            d.MaxEnergy = Wallet.MaxEnergy;
        }

        if (Progress != null) d.MaxStage = Progress.MaxStage;

        d.Heroes.Clear();
        if (Heroes?.Heroes != null)
        {
            foreach (var kv in Heroes.Heroes)
                d.Heroes.Add(new DebugEntry { Key = kv.Key, Value = $"Lv.{kv.Value.Level}/{HeroQualityConfig.GetMaxLevel(kv.Value.Quality)} | Phẩm {kv.Value.Quality} | {kv.Value.Star}★ | Exp {kv.Value.Exp}" });
        }

        d.ActiveTeam.Clear();
        if (Formation != null)
        {
            d.ActiveTeamIndex = Formation.ActiveTeamIndex;
            foreach (var slot in Formation.GetActiveTeam())
                d.ActiveTeam.Add(new DebugEntry { Key = slot.HeroId, Value = $"Slot {slot.SlotIndex}" });
        }

        d.Inventory.Clear();
        if (Inventory?.Items != null)
        {
            foreach (var kv in Inventory.Items)
                d.Inventory.Add(new DebugEntry { Key = kv.Key, Value = "x" + kv.Value });
        }

        d.Equipments.Clear();
        if (Equipments?.Items != null)
        {
            foreach (var kv in Equipments.Items)
            {
                var eq = kv.Value;
                if (eq == null) continue;
                string owner = string.IsNullOrEmpty(eq.EquippedHeroId) ? "Kho" : eq.EquippedHeroId;
                d.Equipments.Add(new DebugEntry { Key = kv.Key, Value = $"{eq.TemplateId} +{eq.EnhanceLevel} [{owner}]" });
            }
        }
#endif
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        if (Application.isPlaying)
        {
            DontDestroyOnLoad(gameObject);
        }
    }

    private void OnDestroy()
    {
        StopListening();
    }

    // =========================================================================
    // TẢI TOÀN BỘ DỮ LIỆU TỪ SERVER DATABASE
    // =========================================================================

    /// <summary>
    /// Nạp toàn bộ 6 Document trong UserData của người chơi từ Firestore Shard hiện tại.
    /// Tối ưu đọc song song cả 6 Document trong 1 lượt (Task.WhenAll).
    /// </summary>
    public void LoadAllUserData(string userId, Action onSuccess = null, Action<string> onFailure = null)
    {
        if (string.IsNullOrEmpty(userId))
        {
            onFailure?.Invoke("UserId không hợp lệ.");
            return;
        }

        CurrentUserId = userId;
        IsDataLoaded = false;

        // Lấy kết nối Firestore của Server người chơi đang chọn (VD: server-01)
        FirebaseFirestore db = GetTargetFirestore();
        CollectionReference userDataCol = db.Collection("Users").Document(userId).Collection("UserData");

        Debug.Log($"[PlayerDataManager] Bắt đầu tải dữ liệu UserData cho UID: {userId}...");

        Task<DocumentSnapshot> taskProfile = userDataCol.Document("Profile").GetSnapshotAsync();
        Task<DocumentSnapshot> taskWallet = userDataCol.Document("Wallet").GetSnapshotAsync();
        Task<DocumentSnapshot> taskHeroes = userDataCol.Document("Heroes").GetSnapshotAsync();
        Task<DocumentSnapshot> taskFormation = userDataCol.Document("Formation").GetSnapshotAsync();
        Task<DocumentSnapshot> taskInventory = userDataCol.Document("Inventory").GetSnapshotAsync();
        Task<DocumentSnapshot> taskProgress = userDataCol.Document("Progress").GetSnapshotAsync();
        Task<DocumentSnapshot> taskEquipments = userDataCol.Document("Equipments").GetSnapshotAsync();

        Task.WhenAll(taskProfile, taskWallet, taskHeroes, taskFormation, taskInventory, taskProgress, taskEquipments)
            .ContinueWithOnMainThread(completedTasks =>
            {
                if (completedTasks.IsFaulted || completedTasks.IsCanceled)
                {
                    string err = completedTasks.Exception?.Flatten().InnerException?.Message ?? "Lỗi tải dữ liệu người chơi.";
                    Debug.LogError($"[PlayerDataManager] Tải dữ liệu thất bại: {err}");
                    onFailure?.Invoke(err);
                    return;
                }

                // 1. Parse Profile
                if (taskProfile.Result.Exists)
                    ApplyProfile(PlayerProfileDocument.FromDictionary(taskProfile.Result.ToDictionary()));

                // 2. Parse Wallet
                if (taskWallet.Result.Exists)
                    ApplyWallet(PlayerWalletDocument.FromDictionary(taskWallet.Result.ToDictionary()));

                // 7. Parse Equipments trước Heroes để CalculateActiveTeamCombatPower tính đủ trang bị
                if (taskEquipments.Result.Exists)
                    ApplyEquipments(PlayerEquipmentsDocument.FromDictionary(taskEquipments.Result.ToDictionary()));

                // 3. Parse Heroes
                if (taskHeroes.Result.Exists)
                    ApplyHeroes(PlayerHeroesDocument.FromDictionary(taskHeroes.Result.ToDictionary()));

                // 4. Parse Formation
                if (taskFormation.Result.Exists)
                    ApplyFormation(PlayerFormationDocument.FromDictionary(taskFormation.Result.ToDictionary()));

                // 5. Parse Inventory
                if (taskInventory.Result.Exists)
                    ApplyInventory(PlayerInventoryDocument.FromDictionary(taskInventory.Result.ToDictionary()));

                // 6. Parse Progress
                if (taskProgress.Result.Exists)
                    ApplyProgress(PlayerProgressDocument.FromDictionary(taskProgress.Result.ToDictionary()));

                IsDataLoaded = true;
                CalculateActiveTeamCombatPower();
                Debug.Log($"[PlayerDataManager] Tải hoàn tất toàn bộ 6 Document cho {Profile.InGameName} (Lv.{Profile.Level}) - Lực chiến đội hình: {Profile.TotalCombatPower:N0} CP");
                OnAllDataLoaded?.Invoke();
                onSuccess?.Invoke();
            });
    }

    /// <summary>
    /// Đăng ký lắng nghe thay đổi thời gian thực (Real-time Snapshot Listener) cho các Document nhạy cảm (Wallet, Profile).
    /// </summary>
    public void StartRealtimeListeners(string userId)
    {
        StopListening();
        if (string.IsNullOrEmpty(userId)) return;

        FirebaseFirestore db = GetTargetFirestore();
        CollectionReference userDataCol = db.Collection("Users").Document(userId).Collection("UserData");

        // Lắng nghe Wallet
        var walletListener = userDataCol.Document("Wallet").Listen(snapshot =>
        {
            if (snapshot.Exists)
            {
                ApplyWallet(PlayerWalletDocument.FromDictionary(snapshot.ToDictionary()));
            }
        });
        activeListeners.Add(walletListener);

        // Lắng nghe Profile
        var profileListener = userDataCol.Document("Profile").Listen(snapshot =>
        {
            if (snapshot.Exists)
            {
                ApplyProfile(PlayerProfileDocument.FromDictionary(snapshot.ToDictionary()));
            }
        });
        activeListeners.Add(profileListener);

        // Lắng nghe Inventory (Túi đồ vật phẩm xếp chồng)
        var inventoryListener = userDataCol.Document("Inventory").Listen(snapshot =>
        {
            if (snapshot.Exists)
            {
                ApplyInventory(PlayerInventoryDocument.FromDictionary(snapshot.ToDictionary()));
            }
        });
        activeListeners.Add(inventoryListener);

        // Lắng nghe Heroes (Danh sách tướng, Cấp độ, Exp, Trang bị)
        var heroesListener = userDataCol.Document("Heroes").Listen(snapshot =>
        {
            if (snapshot.Exists)
            {
                ApplyHeroes(PlayerHeroesDocument.FromDictionary(snapshot.ToDictionary()));
            }
        });
        activeListeners.Add(heroesListener);

        // Lắng nghe Equipments (Kho trang bị thực thể riêng)
        var equipmentsListener = userDataCol.Document("Equipments").Listen(snapshot =>
        {
            if (snapshot.Exists)
            {
                ApplyEquipments(PlayerEquipmentsDocument.FromDictionary(snapshot.ToDictionary()));
            }
        });
        activeListeners.Add(equipmentsListener);
    }

    /// <summary>
    /// Hủy tất cả listener Firestore đang chạy.
    /// </summary>
    public void StopListening()
    {
        foreach (var listener in activeListeners)
        {
            listener?.Stop();
        }
        activeListeners.Clear();
        MailRepository.Instance.StopRealtimeListeners();
    }

    // =========================================================================
    // HÀM CẬP NHẬT TỪNG DOCUMENT & BẮN SỰ KIỆN
    // =========================================================================

    public void ApplyProfile(PlayerProfileDocument newProfile)
    {
        Profile = newProfile ?? new PlayerProfileDocument();
        OnProfileUpdated?.Invoke(Profile);
        RefreshDebugView();
    }

    public void ApplyWallet(PlayerWalletDocument newWallet)
    {
        Wallet = newWallet ?? new PlayerWalletDocument();
        OnWalletUpdated?.Invoke(Wallet);
        RefreshDebugView();
    }

    public void ApplyHeroes(PlayerHeroesDocument newHeroes)
    {
        Heroes = newHeroes ?? new PlayerHeroesDocument();
        CalculateActiveTeamCombatPower();
        OnHeroesUpdated?.Invoke(Heroes);
        RefreshDebugView();
    }

    public void ApplyFormation(PlayerFormationDocument newFormation)
    {
        Formation = newFormation ?? new PlayerFormationDocument();
        CalculateActiveTeamCombatPower();
        OnFormationUpdated?.Invoke(Formation);
        RefreshDebugView();
    }

    public void ApplyInventory(PlayerInventoryDocument newInventory)
    {
        Inventory = newInventory ?? new PlayerInventoryDocument();
        OnInventoryUpdated?.Invoke(Inventory);
        RefreshDebugView();
    }

    public void ApplyProgress(PlayerProgressDocument newProgress)
    {
        Progress = newProgress ?? new PlayerProgressDocument();
        OnProgressUpdated?.Invoke(Progress);
        RefreshDebugView();
    }

    public void ApplyEquipments(PlayerEquipmentsDocument newEquipments)
    {
        Equipments = newEquipments ?? new PlayerEquipmentsDocument();
        CalculateActiveTeamCombatPower();
        OnEquipmentsUpdated?.Invoke(Equipments);
        RefreshDebugView();
    }

    /// <summary>Nạp trọn bộ Document (từ Cloud Function) vào RAM và đánh dấu đã tải xong.</summary>
    public void ApplyBundle(PlayerUserDataBundle bundle)
    {
        if (bundle == null) return;
        ApplyProfile(bundle.Profile);
        ApplyWallet(bundle.Wallet);
        // Nạp Equipments trước Heroes để CalculateActiveTeamCombatPower tính đúng chỉ số trang bị
        ApplyEquipments(bundle.Equipments);
        ApplyHeroes(bundle.Heroes);
        ApplyFormation(bundle.Formation);
        ApplyInventory(bundle.Inventory);
        ApplyProgress(bundle.Progress);
        IsDataLoaded = true;

        // Nếu tài khoản cũ trên Firebase chưa có đội hình khởi tạo, tự động xếp tướng đầu tiên vào ô giữa (Slot 4)
        EnsureDefaultFormationIfEmpty();

        CalculateActiveTeamCombatPower();
        RefreshDebugView();
        OnAllDataLoaded?.Invoke();

        if (Application.isPlaying)
        {
            PlaytimeSessionTracker.EnsureAndStartSession();
        }
    }

    // =========================================================================
    // CÁC HÀM TIỆN ÍCH TRUY VẤN (QUERY HELPERS CHO GAMEPLAY & UI)
    // =========================================================================

    /// <summary>Kiểm tra người chơi có đủ Vàng hay không</summary>
    public bool HasEnoughGold(long cost) => Wallet != null && Wallet.Gold >= cost;

    /// <summary>Kiểm tra người chơi có đủ Kim Cương hay không</summary>
    public bool HasEnoughGems(int cost) => Wallet != null && Wallet.Gems >= cost;

    /// <summary>Kiểm tra người chơi có đủ Thể Lực hay không</summary>
    public bool HasEnoughEnergy(int cost) => Wallet != null && Wallet.Energy >= cost;

    /// <summary>Lấy thông tin Tướng người chơi sở hữu theo HeroId</summary>
    public UserHeroData GetHero(string heroId) => Heroes?.GetHero(heroId);

    /// <summary>Lấy thông tin một thực thể Trang bị theo EquipUid</summary>
    public UserEquipmentData GetEquipment(string equipUid) => Equipments?.GetByUid(equipUid);

    /// <summary>Lấy số lượng vật phẩm trong kho theo ItemId</summary>
    public int GetItemQuantity(string itemId) => Inventory != null ? Inventory.GetQuantity(itemId) : 0;

    /// <summary>Chỉ số đội hình đang được đặt làm mặc định (1..3)</summary>
    public int ActiveTeamIndex => Formation != null ? PlayerFormationDocument.ClampTeamIndex(Formation.ActiveTeamIndex) : 1;

    /// <summary>Lấy danh sách vị trí tướng của một đội hình cụ thể (1..3)</summary>
    public List<FormationSlotData> GetTeamFormation(int teamIndex) => Formation != null ? Formation.GetTeam(teamIndex) : new List<FormationSlotData>();

    /// <summary>Lấy danh sách vị trí tướng trong đội hình đang kích hoạt</summary>
    public List<FormationSlotData> GetActiveTeamFormation() => Formation != null ? Formation.GetActiveTeam() : new List<FormationSlotData>();

    /// <summary>
    /// Đảm bảo tài khoản có ít nhất 1 tướng trong đội hình nếu Document Formation trên Server đang rỗng.
    /// </summary>
    private void EnsureDefaultFormationIfEmpty()
    {
        if (Formation == null) Formation = new PlayerFormationDocument();
        var activeTeam = Formation.GetActiveTeam();
        if (activeTeam.Count == 0 && Heroes != null && Heroes.Heroes != null && Heroes.Heroes.Count > 0)
        {
            string starterHeroId = Heroes.HasHero("hero_hitomi") ? "hero_hitomi" : null;
            if (string.IsNullOrEmpty(starterHeroId))
            {
                foreach (var key in Heroes.Heroes.Keys)
                {
                    starterHeroId = key;
                    break;
                }
            }

            if (!string.IsNullOrEmpty(starterHeroId))
            {
                activeTeam.Add(new FormationSlotData(starterHeroId, 4));
                SyncFormationToServer();
            }
        }
    }

    /// <summary>
    /// Cập nhật danh sách tướng cho một đội hình (1..3) trong Singleton PlayerDataManager và đồng bộ Firebase (có rollback nếu lỗi).
    /// </summary>
    public void SetTeamFormation(int teamIndex, List<FormationSlotData> slots, bool setAsActive = false, bool syncToServer = true, Action onSuccess = null, Action<string> onFailure = null)
    {
        if (Formation == null) Formation = new PlayerFormationDocument();
        int clampedIndex = PlayerFormationDocument.ClampTeamIndex(teamIndex);

        int prevActiveIndex = Formation.ActiveTeamIndex;
        var prevSource = Formation.GetTeam(clampedIndex);
        var prevTeamSlots = new List<FormationSlotData>();
        if (prevSource != null)
        {
            foreach (var s in prevSource)
            {
                if (s != null)
                {
                    prevTeamSlots.Add(new FormationSlotData(s.HeroId, s.SlotIndex));
                }
            }
        }

        Formation.SetTeam(clampedIndex, slots);
        if (setAsActive)
        {
            Formation.ActiveTeamIndex = clampedIndex;
        }

        CalculateActiveTeamCombatPower();
        OnFormationUpdated?.Invoke(Formation);
        RefreshDebugView();

        if (syncToServer)
        {
            SyncFormationToServer(onSuccess, err =>
            {
                Formation.ActiveTeamIndex = prevActiveIndex;
                Formation.SetTeam(clampedIndex, prevTeamSlots);
                CalculateActiveTeamCombatPower();
                OnFormationUpdated?.Invoke(Formation);
                RefreshDebugView();
                onFailure?.Invoke(err);
            });
        }
        else
        {
            onSuccess?.Invoke();
        }
    }

    /// <summary>
    /// Đặt một đội hình (1..3) làm đội hình xuất trận mặc định (ActiveTeamIndex) và đồng bộ lên Firebase.
    /// </summary>
    public void SetActiveTeamIndex(int teamIndex, List<FormationSlotData> updatedTeamSlots = null, bool syncToServer = true, Action onSuccess = null, Action<string> onFailure = null)
    {
        if (Formation == null) Formation = new PlayerFormationDocument();
        int clampedIndex = PlayerFormationDocument.ClampTeamIndex(teamIndex);
        var targetSlots = updatedTeamSlots ?? Formation.GetTeam(clampedIndex);

        if (targetSlots == null || targetSlots.Count < 1)
        {
            onFailure?.Invoke("Đội hình phải có ít nhất 1 nhân vật mới có thể đặt làm mặc định!");
            return;
        }

        SetTeamFormation(clampedIndex, targetSlots, setAsActive: true, syncToServer: syncToServer, onSuccess: onSuccess, onFailure: onFailure);
    }

    /// <summary>
    /// Cập nhật toàn bộ danh sách tướng vào đội hình đang kích hoạt trong Singleton PlayerDataManager và đồng bộ Firebase.
    /// </summary>
    public void SetActiveTeamFormation(List<FormationSlotData> slots, bool syncToServer = true, Action onSuccess = null, Action<string> onFailure = null)
    {
        SetTeamFormation(ActiveTeamIndex, slots, setAsActive: false, syncToServer: syncToServer, onSuccess: onSuccess, onFailure: onFailure);
    }

    /// <summary>
    /// Thêm tướng mới, thay thế tướng, hoặc đổi vị trí tướng sang ô [row, column] trên bàn cờ 3x3 và đồng bộ Firebase.
    /// </summary>
    public bool AddOrMoveHeroInFormation(string heroId, int row, int column, bool syncToServer = true)
    {
        if (Formation == null) Formation = new PlayerFormationDocument();
        bool changed = Formation.SetHeroSlot(heroId, row, column);
        if (!changed) return false;

        CalculateActiveTeamCombatPower();
        OnFormationUpdated?.Invoke(Formation);
        RefreshDebugView();

        if (syncToServer)
        {
            SyncFormationToServer();
        }
        return true;
    }

    /// <summary>
    /// Cấp tướng vào kho sở hữu cục bộ và tự động xếp vào ô trống (ưu tiên <paramref name="preferredSlotIndex"/>)
    /// trong đội hình đang kích hoạt mà không ghi đè tướng đang đứng sẵn.
    /// </summary>
    public bool GrantHeroAndAutoDeployLocally(string heroId, bool autoDeployToFormation, int preferredSlotIndex = 1)
    {
        if (string.IsNullOrWhiteSpace(heroId)) return false;
        string cleanHeroId = heroId.Trim();

        if (Heroes == null) Heroes = new PlayerHeroesDocument();
        if (Formation == null) Formation = new PlayerFormationDocument();

        bool heroesChanged = false;
        if (!Heroes.HasHero(cleanHeroId))
        {
            Heroes.Heroes[cleanHeroId] = new UserHeroData(cleanHeroId, 1, 1);
            heroesChanged = true;
        }

        bool formationChanged = false;
        if (autoDeployToFormation)
        {
            var activeTeam = Formation.GetActiveTeam();
            bool alreadyInTeam = activeTeam.Exists(s =>
                s != null && string.Equals(s.HeroId, cleanHeroId, StringComparison.OrdinalIgnoreCase));

            if (!alreadyInTeam && activeTeam.Count < PlayerFormationDocument.MAX_TEAM_HEROES)
            {
                int[] fallbackOrder = { 1, 0, 2, 3, 5, 4, 6, 7, 8 };
                int chosenSlot = -1;

                if (preferredSlotIndex >= 0 && preferredSlotIndex <= 8 &&
                    !activeTeam.Exists(s => s != null && s.SlotIndex == preferredSlotIndex))
                {
                    chosenSlot = preferredSlotIndex;
                }
                else
                {
                    for (int i = 0; i < fallbackOrder.Length; i++)
                    {
                        int candidate = fallbackOrder[i];
                        if (!activeTeam.Exists(s => s != null && s.SlotIndex == candidate))
                        {
                            chosenSlot = candidate;
                            break;
                        }
                    }
                }

                if (chosenSlot >= 0)
                {
                    activeTeam.Add(new FormationSlotData(cleanHeroId, chosenSlot));
                    formationChanged = true;
                }
            }
        }

        CalculateActiveTeamCombatPower();
        if (heroesChanged) OnHeroesUpdated?.Invoke(Heroes);
        if (formationChanged) OnFormationUpdated?.Invoke(Formation);
        RefreshDebugView();

        return heroesChanged || formationChanged;
    }

    /// <summary>
    /// Hoán đổi vị trí giữa 2 ô [rowA, colA] và [rowB, colB] trên bàn cờ 3x3 và đồng bộ Firebase.
    /// </summary>
    public void SwapHeroesInFormation(int rowA, int colA, int rowB, int colB, bool syncToServer = true)
    {
        if (Formation == null) Formation = new PlayerFormationDocument();
        Formation.SwapSlots(rowA, colA, rowB, colB);

        CalculateActiveTeamCombatPower();
        OnFormationUpdated?.Invoke(Formation);
        RefreshDebugView();

        if (syncToServer)
        {
            SyncFormationToServer();
        }
    }

    /// <summary>
    /// Xóa một tướng theo HeroId khỏi đội hình đang kích hoạt và đồng bộ Firebase.
    /// </summary>
    public bool RemoveHeroFromFormation(string heroId, bool syncToServer = true)
    {
        if (Formation == null) return false;
        bool removed = Formation.RemoveHero(heroId);
        if (!removed) return false;

        CalculateActiveTeamCombatPower();
        OnFormationUpdated?.Invoke(Formation);
        RefreshDebugView();

        if (syncToServer)
        {
            SyncFormationToServer();
        }
        return true;
    }

    /// <summary>
    /// Xóa tướng tại ô [row, column] khỏi đội hình đang kích hoạt và đồng bộ Firebase.
    /// </summary>
    public bool RemoveHeroAtSlotInFormation(int row, int column, bool syncToServer = true)
    {
        if (Formation == null) return false;
        bool removed = Formation.RemoveAtSlot(row, column);
        if (!removed) return false;

        CalculateActiveTeamCombatPower();
        OnFormationUpdated?.Invoke(Formation);
        RefreshDebugView();

        if (syncToServer)
        {
            SyncFormationToServer();
        }
        return true;
    }

    /// <summary>
    /// Xóa toàn bộ tướng khỏi đội hình đang kích hoạt và đồng bộ Firebase.
    /// </summary>
    public void ClearActiveTeamFormation(bool syncToServer = true)
    {
        if (Formation == null) return;
        Formation.ClearActiveTeam();

        CalculateActiveTeamCombatPower();
        OnFormationUpdated?.Invoke(Formation);
        RefreshDebugView();

        if (syncToServer)
        {
            SyncFormationToServer();
        }
    }

    /// <summary>
    /// Đồng bộ Document Formation hiện tại và TotalCombatPower lên Firebase qua PlayerUserDataRepository.
    /// </summary>
    public void SyncFormationToServer(Action onSuccess = null, Action<string> onFailure = null)
    {
        if (Formation == null)
        {
            onSuccess?.Invoke();
            return;
        }

        // Chỉ gọi lên Server khi người dùng đã đăng nhập hợp lệ
        var auth = FirebaseAuthService.Instance;
        if (auth == null || auth.CurrentUser == null)
        {
            onSuccess?.Invoke();
            return;
        }

        string serverId = PlayerSessionManager.Instance != null
            ? PlayerSessionManager.Instance.CurrentServerId
            : "server-1";

        long totalCp = Profile != null ? Profile.TotalCombatPower : 0;
        PlayerUserDataRepository.Instance.SaveFormation(serverId, Formation, totalCp, onSuccess, onFailure);
    }

    /// <summary>
    /// [Zero-Trust] Client không được phép ghi trực tiếp toàn bộ Document Inventory lên Firestore Shard.
    /// Mọi thay đổi vật phẩm phải thông qua các Cloud Functions chuyên biệt (useItem, useHeroExpBatch, addInventoryItems, rollHeroGacha).
    /// </summary>
    public void SyncInventoryToServer(Action onSuccess = null, Action<string> onFailure = null)
    {
        Debug.LogWarning("[PlayerDataManager] SyncInventoryToServer bị vô hiệu hóa theo chuẩn Zero-Trust (không ghi trực tiếp Inventory từ Client).");
        onSuccess?.Invoke();
    }

    /// <summary>
    /// Thêm vật phẩm thông qua Cloud Function 'addInventoryItems' (chỉ dành cho Admin/Developer).
    /// Không tự ý cộng vào Singleton trước khi Server xác nhận.
    /// </summary>
    public void AddInventoryItems(Dictionary<string, int> itemsToAdd, bool syncToServer = true, Action onSuccess = null, Action<string> onFailure = null)
    {
        if (itemsToAdd == null || itemsToAdd.Count == 0)
        {
            onSuccess?.Invoke();
            return;
        }

        if (syncToServer && InventoryService.Instance != null)
        {
            InventoryService.Instance.AddItemsAndSaveToFirestore(itemsToAdd, (ok, msg) =>
            {
                if (ok) onSuccess?.Invoke();
                else onFailure?.Invoke(msg);
            });
            return;
        }

        if (Inventory == null) Inventory = new PlayerInventoryDocument();
        if (Inventory.Items == null) Inventory.Items = new Dictionary<string, int>();

        foreach (var kv in itemsToAdd)
        {
            if (kv.Value <= 0) continue;
            Inventory.Items[kv.Key] = Inventory.GetQuantity(kv.Key) + kv.Value;
        }

        ApplyInventory(Inventory);
        onSuccess?.Invoke();
    }

    /// <summary>Lấy số sao đã chiến thắng tại một ải PVE</summary>
    public int GetStageStars(string stageId) => Progress != null ? Progress.GetStarsForStage(stageId) : 0;

    /// <summary>
    /// Tra cứu cấu hình HeroStats theo ID tướng (SystemConfigManager Cache > Resources > AssetDatabase).
    /// </summary>
    public HeroStats ResolveHeroStats(string heroId)
    {
        if (string.IsNullOrEmpty(heroId)) return null;

        HeroStats stats = null;
        if (SystemConfigManager.Instance != null)
        {
            stats = SystemConfigManager.Instance.GetHeroStats(heroId);
        }

        if (stats == null)
        {
            string cleanName = heroId.Replace("hero_", "");
            stats = CombatResourceCache.GetHeroStats($"Hero/{cleanName}") 
                 ?? CombatResourceCache.GetHeroStats($"Hero/{heroId}");
#if UNITY_EDITOR
            if (stats == null)
            {
                string capName = char.ToUpper(cleanName[0]) + cleanName.Substring(1);
                stats = UnityEditor.AssetDatabase.LoadAssetAtPath<HeroStats>($"Assets/DataObject/Hero/{capName}.asset")
                     ?? UnityEditor.AssetDatabase.LoadAssetAtPath<HeroStats>($"Assets/DataObject/Hero/{cleanName}.asset");
            }
#endif
        }
        return stats;
    }

    /// <summary>
    /// Tính Lực chiến (Combat Power) của một heroId cụ thể dựa trên cấp độ, số sao và kỹ năng sở hữu.
    /// </summary>
    public long GetHeroCombatPower(string heroId)
    {
        if (string.IsNullOrEmpty(heroId)) return 0;

        UserHeroData entry = GetHero(heroId);
        int level = entry != null ? Mathf.Max(1, entry.Level) : 1;
        int star = entry != null ? Mathf.Max(1, entry.Star) : 1;

        HeroStats stats = ResolveHeroStats(heroId);
        if (stats == null) return 1000;

        if (entry == null)
        {
            entry = new UserHeroData(heroId, level, star);
        }

        var runtime = HeroStatService.CreateRuntimeStats(stats, entry);

        return CalculateHeroCombatPower(
            entry,
            runtime.MaxHp,
            runtime.Atk,
            runtime.Def,
            runtime.Speed,
            runtime.CritRate,
            runtime.CritDamage
        );
    }

    /// <summary>
    /// [Cách 1] Tính tổng lực chiến của Đội hình đang ra trận (Active Team Combat Power).
    /// Đọc trực tiếp từ Singleton PlayerDataManager (Document Formation),
    /// tính tổng CP của các tướng trong đội hình xuất trận và đồng bộ vào Profile.TotalCombatPower.
    /// </summary>
    public long CalculateActiveTeamCombatPower()
    {
        HashSet<string> teamHeroIds = new HashSet<string>();

        // 1. Đọc trực tiếp từ Singleton Formation Document
        if (Formation != null)
        {
            var activeSlots = Formation.GetActiveTeam();
            if (activeSlots != null)
            {
                foreach (var slot in activeSlots)
                {
                    if (slot != null && !string.IsNullOrEmpty(slot.HeroId))
                    {
                        teamHeroIds.Add(slot.HeroId);
                    }
                }
            }
        }

        // 2. Chỉ dùng fallback mẫu khi chạy thử trực tiếp Scene lẻ trong Editor mà chưa tải dữ liệu Server
        if (teamHeroIds.Count == 0 && !IsDataLoaded)
        {
            if (Heroes != null && Heroes.Heroes != null && Heroes.Heroes.Count > 0)
            {
                foreach (var kv in Heroes.Heroes)
                {
                    teamHeroIds.Add(kv.Key);
                    break;
                }
            }
            else
            {
                teamHeroIds.Add("hero_hitomi");
            }
        }

        // 3. Tính tổng CP các tướng xuất trận
        long totalCp = 0;
        foreach (var heroId in teamHeroIds)
        {
            totalCp += GetHeroCombatPower(heroId);
        }

        // 4. Đồng bộ vào Profile trong phiên hiện tại (chỉ cập nhật TotalCombatPower trực tiếp, tránh kích hoạt lại event gây lặp)
        if (Profile != null)
        {
            Profile.TotalCombatPower = totalCp;
        }

        Debug.Log($"[PlayerDataManager] ⚔️ Tính lực chiến Đội hình ({teamHeroIds.Count} tướng): {totalCp:N0} CP");
        RefreshDebugView();
        return totalCp;
    }

    /// <summary>
    /// Tính toán Lực chiến (Combat Power - CP) của Tướng theo công thức kỹ thuật dự án:
    /// CP = (HP * 0.2) + (ATK * 5) + (DEF * 3) + (SPD * 15) + (CritRate * 25) + ((CritDmg - 100) * 15) + (Star * 500) + (SkillSum * 200)
    /// </summary>
    public long CalculateHeroCombatPower(UserHeroData hero, float hp, float atk, float def, float spd, float critRate, float critDmg)
    {
        if (hero == null) return 0;

        int starBonus = hero.Star * 500;
        int skillSum = 0;
        if (hero.SkillLvs != null)
        {
            foreach (var lv in hero.SkillLvs) skillSum += lv;
        }
        int skillBonus = skillSum * 200;

        float critDmgBonus = Mathf.Max(0f, critDmg - 100f) * 15f;
        float baseCp = (hp * 0.2f) + (atk * 5f) + (def * 3f) + (spd * 15f) + (critRate * 25f) + critDmgBonus;

        return (long)Math.Round(baseCp + starBonus + skillBonus);
    }

    /// <summary>
    /// Xóa toàn bộ dữ liệu lưu trong bộ nhớ khi người chơi Đăng xuất (Logout) hoặc chuyển Server.
    /// </summary>
    public void Clear()
    {
        StopListening();
        Profile = new PlayerProfileDocument();
        Wallet = new PlayerWalletDocument();
        Heroes = new PlayerHeroesDocument();
        Formation = new PlayerFormationDocument();
        Inventory = new PlayerInventoryDocument();
        Progress = new PlayerProgressDocument();
        Equipments = new PlayerEquipmentsDocument();
        IsDataLoaded = false;
        RefreshDebugView();
        CurrentUserId = "";
        Debug.Log("[PlayerDataManager] Đã dọn dẹp (Clear) toàn bộ dữ liệu người chơi.");
    }

    /// <summary>
    /// Helper lấy instance Firestore kết nối đúng database shard hiện tại.
    /// </summary>
    private FirebaseFirestore GetTargetFirestore()
    {
        if (PlayerSessionManager.Instance != null)
        {
            return PlayerSessionManager.Instance.GetCurrentServerDatabase();
        }
        return FirebaseFirestore.DefaultInstance;
    }
}

