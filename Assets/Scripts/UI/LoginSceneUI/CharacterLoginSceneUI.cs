using System.Collections;
using UnityEngine;

/// <summary>
/// [View] Điều khiển Animator của nhân vật ở Login Scene.
/// Chờ 2 giây rồi đổi trạng thái Animator sang "Started".
/// Chỉ bắt đầu khi được gọi từ <see cref="LoginSceneView"/> sau khi dữ liệu đã tải xong.
/// </summary>
public class CharacterLoginSceneUI : MonoBehaviour
{
    [SerializeField] private Animator animator;
    

    /// <summary>
    /// Khởi động đếm ngược 2 giây rồi chuyển Animator sang trạng thái "Started".
    /// Gọi từ LoginSceneView sau khi dữ liệu load thành công.
    /// </summary>
    public void StartAnimation()
    {
        StartCoroutine(AnimationRoutine());
    }
    private IEnumerator AnimationRoutine()
    {
        yield return new WaitForSeconds(0.9f);
        if (animator != null)
            animator.SetBool("Started", true);
    }
}

