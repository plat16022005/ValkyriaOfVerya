using UnityEngine;

/// <summary>
/// [View] Tự động xoay GameObject quanh một trục nhất định theo thời gian.
/// Thường dùng cho các hiệu ứng VFX: Vòng tròn ma pháp, hào quang buff, khiên chắn năng lượng.
/// </summary>
[DisallowMultipleComponent]
public class AutoRotateView : MonoBehaviour
{
    [Tooltip("Tốc độ và trục xoay (độ/giây). Đối với tấm Quad nằm ngang, thường xoay quanh trục Z.")]
    [SerializeField] private Vector3 rotationSpeed = new Vector3(0f, 0f, 25f);

    [Tooltip("Không gian xoay: Self (tương đối theo object) hoặc World")]
    [SerializeField] private Space rotationSpace = Space.Self;

    private void Update()
    {
        transform.Rotate(rotationSpeed * Time.deltaTime, rotationSpace);
    }
}
