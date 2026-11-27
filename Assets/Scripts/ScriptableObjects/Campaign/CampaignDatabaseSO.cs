using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [ScriptableObject] Cơ sở dữ liệu trung tâm chứa danh sách tất cả các Chương Chiến dịch / Cốt truyện (<see cref="CampaignChapterSO"/>).
/// <para>
/// - Tự động nạp từ <c>Resources/Configs/CampaignDatabase</c> hoặc <c>Assets/DataObject/Campaign/CampaignDatabase.asset</c>.
/// - Cho phép thiết kế và chỉnh sửa trực tiếp các Chương, Ải, Đội hình Quái, Phần thưởng và Mốc sao Rương trên Unity Inspector.
/// - Tích hợp cơ chế tự khởi tạo dữ liệu chuẩn cho 4 Chương nếu chưa có asset hoặc trường bị trống, đảm bảo game luôn chạy mượt.
/// </para>
/// </summary>
[CreateAssetMenu(fileName = "CampaignDatabase", menuName = "Game Config/Campaign/Campaign Database")]
public class CampaignDatabaseSO : ScriptableObject
{
    private static CampaignDatabaseSO instance;
    public static CampaignDatabaseSO Instance
    {
        get
        {
            if (instance == null)
            {
                instance = Resources.Load<CampaignDatabaseSO>("Configs/CampaignDatabase")
                        ?? Resources.Load<CampaignDatabaseSO>("CampaignDatabase");

#if UNITY_EDITOR
                if (instance == null)
                {
                    instance = UnityEditor.AssetDatabase.LoadAssetAtPath<CampaignDatabaseSO>("Assets/DataObject/Campaign/CampaignDatabase.asset")
                            ?? UnityEditor.AssetDatabase.LoadAssetAtPath<CampaignDatabaseSO>("Assets/Resources/Configs/CampaignDatabase.asset");
                }
#endif
                if (instance == null)
                {
                    instance = CreateInstance<CampaignDatabaseSO>();
                    instance.EnsureDefaultChaptersPopulated();
                }
                else
                {
                    instance.EnsureDefaultChaptersPopulated();
                }
            }
            return instance;
        }
    }

    [Header("── Danh Sách Chương Chiến Dịch (Chapters) ──")]
    [Tooltip("Kéo các ScriptableObject CampaignChapterSO theo thứ tự Chương 1, 2, 3, 4... vào đây")]
    [SerializeField] private List<CampaignChapterSO> chapters = new List<CampaignChapterSO>();

    [Header("── Cấu Hình Chung Chiến Dịch ───────────────")]
    [Tooltip("Năng lượng tiêu hao mặc định cho mỗi lần vào đánh ải (Mặc định: 5)")]
    [SerializeField] private int defaultEnergyCostPerBattle = 5;

    [Header("── Hình Ảnh Rương Theo Giá Trị Phần Thưởng (4 Bậc) ─")]
    [Tooltip("Danh sách 4 Sprite hình rương tăng dần theo giá trị phần thưởng: [0] Rương Thường, [1] Rương Xanh, [2] Rương Vàng, [3] Rương Hoàng Kim Có Cánh")]
    [SerializeField] private List<Sprite> chestTierSprites = new List<Sprite>();

    public IReadOnlyList<CampaignChapterSO> Chapters
    {
        get
        {
            EnsureDefaultChaptersPopulated();
            return chapters;
        }
    }

    public int DefaultEnergyCostPerBattle => Mathf.Max(0, defaultEnergyCostPerBattle);
    public IReadOnlyList<Sprite> ChestTierSprites => chestTierSprites;

    /// <summary>
    /// Lấy Sprite hình rương theo bậc giá trị phần thưởng (0..3).
    /// </summary>
    public Sprite ResolveChestSpriteByTier(int tierIndex)
    {
#if UNITY_EDITOR
        if (chestTierSprites == null || chestTierSprites.Count == 0)
        {
            UnityEngine.Object[] allSprites = UnityEditor.AssetDatabase.LoadAllAssetRepresentationsAtPath(
                "Assets/Image/UI/c8e120dd-2e43-4051-80aa-ede4bb173beb.png");
            if (allSprites != null && allSprites.Length > 0)
            {
                if (chestTierSprites == null) chestTierSprites = new List<Sprite>();
                string[] spriteNames =
                {
                    "c8e120dd-2e43-4051-80aa-ede4bb173beb_1",
                    "c8e120dd-2e43-4051-80aa-ede4bb173beb_2",
                    "c8e120dd-2e43-4051-80aa-ede4bb173beb_3",
                    "c8e120dd-2e43-4051-80aa-ede4bb173beb_4"
                };
                for (int s = 0; s < spriteNames.Length; s++)
                {
                    for (int a = 0; a < allSprites.Length; a++)
                    {
                        if (allSprites[a] is Sprite sp && sp.name == spriteNames[s])
                        {
                            chestTierSprites.Add(sp);
                            break;
                        }
                    }
                }
            }
        }
#endif
        if (chestTierSprites == null || chestTierSprites.Count == 0) return null;
        int clamped = Mathf.Clamp(tierIndex, 0, chestTierSprites.Count - 1);
        return chestTierSprites[clamped];
    }

    /// <summary>
    /// Chọn bậc hình ảnh Rương (0..3) trực tiếp theo mốc sao (<paramref name="requiredStars"/>): mốc sao càng cao thì bậc rương càng cao.
    /// </summary>
    public static int ResolveChestVisualTierByRequiredStars(int requiredStars)
    {
        if (requiredStars >= 12) return 3; // Bậc 4: Rương Hoàng Kim Có Cánh (VD: mốc 12 - 15 sao)
        if (requiredStars >= 8) return 2;  // Bậc 3: Rương Vàng Tím (VD: mốc 9 sao)
        if (requiredStars >= 5) return 1;  // Bậc 2: Rương Xanh Lam (VD: mốc 6 sao)
        return 0;                          // Bậc 1: Rương Xám Tím (VD: mốc 3 sao)
    }

    private void OnEnable()
    {
        EnsureDefaultChaptersPopulated();
    }

    public CampaignChapterSO GetChapterByNumber(int chapterNumber)
    {
        EnsureDefaultChaptersPopulated();
        for (int i = 0; i < chapters.Count; i++)
        {
            if (chapters[i] != null && chapters[i].ChapterNumber == chapterNumber)
            {
                return chapters[i];
            }
        }
        int idx = Mathf.Clamp(chapterNumber - 1, 0, Mathf.Max(0, chapters.Count - 1));
        return chapters.Count > 0 ? chapters[idx] : null;
    }

    public CampaignChapterSO GetChapterById(string chapterId)
    {
        if (string.IsNullOrWhiteSpace(chapterId)) return GetChapterByNumber(1);
        EnsureDefaultChaptersPopulated();
        string target = chapterId.Trim();
        for (int i = 0; i < chapters.Count; i++)
        {
            if (chapters[i] != null && string.Equals(chapters[i].ChapterId, target, StringComparison.OrdinalIgnoreCase))
            {
                return chapters[i];
            }
        }
        return GetChapterByNumber(1);
    }

    public CampaignStageConfig FindStage(string stageId, out CampaignChapterSO ownerChapter)
    {
        ownerChapter = null;
        if (string.IsNullOrWhiteSpace(stageId)) return null;
        EnsureDefaultChaptersPopulated();

        string cleanId = NormalizeStageId(stageId);
        for (int i = 0; i < chapters.Count; i++)
        {
            var ch = chapters[i];
            if (ch == null) continue;
            var st = ch.GetStageById(cleanId);
            if (st != null)
            {
                ownerChapter = ch;
                return st;
            }
        }
        return null;
    }

    /// <summary>
    /// Lấy danh sách toàn bộ mã ải theo đúng thứ tự vượt ải từ Chương 1 đến Chương cuối.
    /// </summary>
    public List<string> GetAllOrderedStageIds()
    {
        EnsureDefaultChaptersPopulated();
        var list = new List<string>();
        for (int i = 0; i < chapters.Count; i++)
        {
            var ch = chapters[i];
            if (ch == null || ch.Stages == null) continue;
            for (int j = 0; j < ch.Stages.Count; j++)
            {
                var st = ch.Stages[j];
                if (st != null && !string.IsNullOrWhiteSpace(st.stageId))
                {
                    list.Add(st.stageId.Trim());
                }
            }
        }
        return list;
    }

    public static string NormalizeStageId(string rawStageId)
    {
        if (string.IsNullOrWhiteSpace(rawStageId)) return "1-1";
        string s = rawStageId.Trim().ToLowerInvariant();
        if (s.StartsWith("stage_"))
        {
            s = s.Substring(6);
        }
        s = s.Replace('_', '-');
        return s;
    }

    /// <summary>
    /// Đảm bảo Database luôn có đủ 4 Chương mặc định nếu người dùng chưa gán hoặc asset con còn trống.
    /// </summary>
    public void EnsureDefaultChaptersPopulated()
    {
        if (chapters == null)
        {
            chapters = new List<CampaignChapterSO>();
        }

        // Xóa các phần tử null
        chapters.RemoveAll(c => c == null);

        if (chapters.Count > 0)
        {
            return;
        }

        chapters.Add(CreateDefaultChapterSO(
            chapterNum: 1,
            title: "Lục địa Veyra",
            desc: "Lục địa Veyra, nơi khởi nguồn mọi điều huyền bí. Cùng các Valkyria tìm hiểu mọi sự thật.",
            basePower: 5000,
            baseGold: 1000));
    }

    public static CampaignChapterSO CreateDefaultChapterSO(
        int chapterNum,
        string title,
        string desc,
        long basePower,
        int baseGold)
    {
        var chapter = CreateInstance<CampaignChapterSO>();
        chapter.name = $"Chapter_{chapterNum}";

        string[] stageTitles =
        {
            "Tiền Đồn Biên Giới",
            "Rừng Sương Mù",
            "Hẻm Núi Phục Kích",
            "Pháo Đài Canh Gác",
            "Quyết Chiến Thủ Lĩnh"
        };

        string[] enemyHeroPool =
        {
            "hero_hitomi",
            "hero_ayu",
            "hero_mika",
            "hero_neve",
            "hero_setsuna",
            "hero_yuki",
            "hero_yuuha",
            "hero_irina"
        };

        string[] enemyNamePool =
        {
            "Kỵ Sĩ Tiền Phong",
            "Xạ Thủ Bóng Đêm",
            "Thiết Giáp Hộ Vệ",
            "Pháp Sư Băng Giá",
            "Kiếm Khách Lưuong Vong",
            "Sát Thủ Ám Ảnh",
            "Thủ Lĩnh Quân Đoàn",
            "Tư Tế Hư Không"
        };

        var stages = new List<CampaignStageConfig>();
        for (int s = 1; s <= 5; s++)
        {
            string stageCode = $"{chapterNum}-{s}";
            bool isBossStage = (s == 5);
            long stagePower = basePower + (s - 1) * (basePower / 2) + (isBossStage ? basePower / 2 : 0);
            int stageGold = baseGold + (s - 1) * (baseGold / 3);
            int firstClearGems = isBossStage ? 100 : 50;
            int expCardQty = isBossStage ? 5 : (2 + s / 2);
            string expItemId = chapterNum >= 3 ? "item_02" : "item_01";

            var rewards = new List<CampaignRewardEntry>
            {
                new CampaignRewardEntry
                {
                    rewardKind = CampaignRewardKind.Gems,
                    quantity = firstClearGems,
                    firstClearOnly = true
                },
                new CampaignRewardEntry
                {
                    rewardKind = CampaignRewardKind.Gold,
                    quantity = stageGold,
                    firstClearOnly = false
                },
                new CampaignRewardEntry
                {
                    rewardKind = CampaignRewardKind.Item,
                    itemId = expItemId,
                    quantity = expCardQty,
                    firstClearOnly = false
                }
            };

            if (isBossStage)
            {
                rewards.Add(new CampaignRewardEntry
                {
                    rewardKind = CampaignRewardKind.Item,
                    itemId = "item_04",
                    quantity = 1,
                    firstClearOnly = true
                });
            }

            float statScale = 1f + (chapterNum - 1) * 0.85f + (s - 1) * 0.22f;
            var enemies = new List<CampaignEnemySlotConfig>();
            int enemyCount = isBossStage ? 4 : Mathf.Min(4, 2 + s / 2);

            int[,] positions =
            {
                { 0, 1 },
                { 0, 0 },
                { 1, 2 },
                { 2, 1 }
            };

            for (int e = 0; e < enemyCount; e++)
            {
                int poolIdx = ((chapterNum - 1) * 3 + s + e) % enemyHeroPool.Length;
                bool isBossUnit = isBossStage && (e == enemyCount - 1);
                float bossMult = isBossUnit ? 1.45f : 1.0f;

                enemies.Add(new CampaignEnemySlotConfig
                {
                    enemyId = enemyHeroPool[poolIdx],
                    enemyName = isBossUnit ? $"Thủ Lĩnh {enemyNamePool[poolIdx]}" : enemyNamePool[poolIdx],
                    row = positions[e, 0],
                    column = positions[e, 1],
                    hp = Mathf.Round(1300f * statScale * bossMult),
                    atk = Mathf.Round(115f * statScale * bossMult),
                    def = Mathf.Round(35f * statScale * bossMult),
                    speed = Mathf.Round(90f + s * 3f + (isBossUnit ? 8f : 0f))
                });
            }

            stages.Add(new CampaignStageConfig
            {
                stageId = stageCode,
                stageTitle = stageTitles[s - 1],
                targetObjective = isBossStage
                    ? $"Đánh bại Thủ Lĩnh ải {stageCode}"
                    : "Tiêu diệt toàn bộ kẻ địch",
                energyCost = 5,
                recommendedPower = stagePower,
                starConditions = new List<CampaignStarConditionConfig>
                {
                    new CampaignStarConditionConfig
                    {
                        conditionType = CampaignStarConditionType.WinBattle,
                        parameterValue = 0
                    },
                    new CampaignStarConditionConfig
                    {
                        conditionType = CampaignStarConditionType.MaxRounds,
                        parameterValue = isBossStage ? 12 : 10
                    },
                    new CampaignStarConditionConfig
                    {
                        conditionType = CampaignStarConditionType.MaxFallenAllies,
                        parameterValue = 0
                    }
                },
                rewards = rewards,
                enemyWave = enemies
            });
        }

        // Mặc định mỗi Chương có 4 rương mốc sao (3 - 6 - 9 - 15 sao), có thể chỉnh tự do trong Inspector
        int[] defaultChestStars = { 3, 6, 9, 15 };
        var chests = new List<CampaignChestMilestoneConfig>();
        for (int c = 0; c < defaultChestStars.Length; c++)
        {
            int reqStars = defaultChestStars[c];
            bool isFinalChest = (c == defaultChestStars.Length - 1);
            var chestRewards = new List<CampaignRewardEntry>
            {
                new CampaignRewardEntry
                {
                    rewardKind = CampaignRewardKind.Gems,
                    quantity = (c + 1) * 50 * chapterNum
                },
                new CampaignRewardEntry
                {
                    rewardKind = CampaignRewardKind.Gold,
                    quantity = (c + 1) * baseGold
                }
            };

            if (isFinalChest)
            {
                chestRewards.Add(new CampaignRewardEntry
                {
                    rewardKind = CampaignRewardKind.Item,
                    itemId = "item_04",
                    quantity = 2
                });
            }

            chests.Add(new CampaignChestMilestoneConfig
            {
                chestId = $"ch{chapterNum}_chest_{c + 1}_{reqStars}s",
                requiredStars = reqStars,
                rewards = chestRewards
            });
        }

        chapter.ConfigureRuntimeData(
            number: chapterNum,
            id: $"chapter_{chapterNum}",
            label: $"Chương {chapterNum}",
            title: title,
            description: desc,
            stageList: stages,
            chestList: chests);

        return chapter;
    }

#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
    private static void EditorEnsureCampaignAssetsCreated()
    {
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode || UnityEditor.EditorApplication.isCompiling)
            {
                return;
            }
            CreateOrLoadEditorAssets(logWhenCreated: true);
        };
    }

    [ContextMenu("Khởi Tạo / Đồng Bộ Asset Chiến Dịch (Assets/DataObject/Campaign)")]
    public void EditorGenerateCampaignAssetsMenu()
    {
        CreateOrLoadEditorAssets(logWhenCreated: true);
    }

    public static void CreateOrLoadEditorAssets(bool logWhenCreated)
    {
        const string campaignFolder = "Assets/DataObject/Campaign";
        const string resourcesConfigsFolder = "Assets/Resources/Configs";
        const string dbAssetPath = "Assets/Resources/Configs/CampaignDatabase.asset";

        if (!UnityEditor.AssetDatabase.IsValidFolder("Assets/DataObject"))
        {
            UnityEditor.AssetDatabase.CreateFolder("Assets", "DataObject");
        }
        if (!UnityEditor.AssetDatabase.IsValidFolder(campaignFolder))
        {
            UnityEditor.AssetDatabase.CreateFolder("Assets/DataObject", "Campaign");
        }
        if (!UnityEditor.AssetDatabase.IsValidFolder("Assets/Resources"))
        {
            UnityEditor.AssetDatabase.CreateFolder("Assets", "Resources");
        }
        if (!UnityEditor.AssetDatabase.IsValidFolder(resourcesConfigsFolder))
        {
            UnityEditor.AssetDatabase.CreateFolder("Assets/Resources", "Configs");
        }

        GameObject chapter1MapPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/Chapter/Chapter1.prefab");

        var defaultTemplates = new[]
        {
            (num: 1, title: "Lục địa Veyra", desc: "Lục địa Veyra, nơi khởi nguồn mọi điều huyền bí. Cùng các Valkyria tìm hiểu mọi sự thật.", power: 5000L, gold: 1000)
        };

        bool anyCreated = false;
        var chapterAssets = new List<CampaignChapterSO>();

        for (int i = 0; i < defaultTemplates.Length; i++)
        {
            var tpl = defaultTemplates[i];
            string chPath = $"{campaignFolder}/CampaignChapter_{tpl.num}.asset";
            var existingCh = UnityEditor.AssetDatabase.LoadAssetAtPath<CampaignChapterSO>(chPath);
            if (existingCh == null)
            {
                existingCh = CreateDefaultChapterSO(tpl.num, tpl.title, tpl.desc, tpl.power, tpl.gold);
                if (tpl.num == 1 && chapter1MapPrefab != null)
                {
                    existingCh.ConfigureRuntimeData(
                        tpl.num,
                        $"chapter_{tpl.num}",
                        $"Chương {tpl.num}",
                        tpl.title,
                        tpl.desc,
                        new List<CampaignStageConfig>(existingCh.Stages),
                        new List<CampaignChestMilestoneConfig>(existingCh.ChestMilestones),
                        chapter1MapPrefab);
                }
                UnityEditor.AssetDatabase.CreateAsset(existingCh, chPath);
                anyCreated = true;
            }
            chapterAssets.Add(existingCh);
        }

        var dbAsset = UnityEditor.AssetDatabase.LoadAssetAtPath<CampaignDatabaseSO>(dbAssetPath);
        if (dbAsset == null)
        {
            dbAsset = CreateInstance<CampaignDatabaseSO>();
            dbAsset.chapters = chapterAssets;
            dbAsset.defaultEnergyCostPerBattle = 5;
            UnityEditor.AssetDatabase.CreateAsset(dbAsset, dbAssetPath);
            anyCreated = true;
        }
        else if (dbAsset.chapters == null || dbAsset.chapters.Count == 0 || dbAsset.chapters.Exists(c => c == null))
        {
            dbAsset.chapters = chapterAssets;
            UnityEditor.EditorUtility.SetDirty(dbAsset);
            anyCreated = true;
        }

        if (anyCreated)
        {
            UnityEditor.AssetDatabase.SaveAssets();
            if (logWhenCreated)
            {
                Debug.Log("[CampaignDatabaseSO] Đã tự động khởi tạo bộ ScriptableObject Chiến dịch tại Assets/DataObject/Campaign/ và Assets/Resources/Configs/CampaignDatabase.asset.");
            }
        }
    }
#endif
}
