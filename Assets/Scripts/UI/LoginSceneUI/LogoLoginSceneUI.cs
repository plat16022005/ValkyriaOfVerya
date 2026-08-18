using UnityEngine;
using System.Collections;

public class LogoLoginSceneUI : MonoBehaviour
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
        yield return new WaitForSeconds(1.9f);
        if (animator != null)
            animator.SetBool("Started", true);
    }
}
