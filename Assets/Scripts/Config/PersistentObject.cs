using UnityEngine;

/// <summary>
/// Gắn script này vào bất kỳ GameObject nào trong Hierarchy
/// để tự động gọi DontDestroyOnLoad — không cần viết trong từng service.
/// </summary>
public class PersistentObject : MonoBehaviour
{
    private void Awake()
    {
        DontDestroyOnLoad(gameObject);
    }
}
