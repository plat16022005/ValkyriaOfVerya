using UnityEngine;
using UnityEngine.UI;

namespace Valkyria.UI
{
    /// <summary>
    /// Component gắn vào GameObject có UI Image để tạo panel hiệu ứng kính mờ (Frosted Glass / Background Blur).
    /// Yêu cầu Canvas phải ở chế độ 'Screen Space - Camera' hoặc 'World Space'.
    /// </summary>
    [RequireComponent(typeof(Image))]
    [ExecuteAlways]
    [AddComponentMenu("UI/Effects/Frosted Glass Panel")]
    public class FrostedGlassPanel : MonoBehaviour
    {
        [Header("Frosted Glass Blur")]
        [Tooltip("Độ mờ của hậu cảnh (0 = rõ nét, 25 = rất mờ)")]
        [Range(0f, 25f)]
        [SerializeField] private float blurRadius = 6.0f;

        [Tooltip("Màu phủ lên kính (Alpha quyết định tỷ lệ giữa màu phủ và hình mờ phía sau)")]
        [SerializeField] private Color tintColor = new Color(0.10f, 0.12f, 0.18f, 0.70f);

        [Tooltip("Điều chỉnh độ sáng/tối của kính")]
        [Range(-0.5f, 0.5f)]
        [SerializeField] private float brightnessAdjust = 0.0f;

        [Tooltip("Độ hạt nhám bề mặt kính (Frosted noise)")]
        [Range(0f, 0.15f)]
        [SerializeField] private float frostedGrain = 0.02f;

        [Header("Viền sáng (Edge Highlight)")]
        [Tooltip("Độ dày viền sáng quanh kính (0 = tắt)")]
        [Range(0f, 0.5f)]
        [SerializeField] private float edgeThickness = 0.02f;

        [Tooltip("Màu viền sáng")]
        [SerializeField] private Color edgeGlowColor = new Color(1f, 1f, 1f, 0.25f);

        private static readonly int PropBlurRadius = Shader.PropertyToID("_BlurRadius");
        private static readonly int PropColor = Shader.PropertyToID("_Color");
        private static readonly int PropGlassDarken = Shader.PropertyToID("_GlassDarken");
        private static readonly int PropFrostNoise = Shader.PropertyToID("_FrostNoise");
        private static readonly int PropEdgeThickness = Shader.PropertyToID("_EdgeGlowThickness");
        private static readonly int PropEdgeColor = Shader.PropertyToID("_EdgeGlowColor");

        private Image _targetImage;
        private Material _instancedMaterial;

        public float BlurRadius
        {
            get => blurRadius;
            set { blurRadius = value; ApplyProperties(); }
        }

        public Color TintColor
        {
            get => tintColor;
            set { tintColor = value; ApplyProperties(); }
        }

        private void Awake()
        {
            EnsureSetup();
            CheckCanvasMode();
        }

        private void OnEnable()
        {
            EnsureSetup();
            ApplyProperties();
        }

        private void OnValidate()
        {
            EnsureSetup();
            ApplyProperties();
        }

        private void OnDestroy()
        {
            if (_instancedMaterial != null)
            {
                if (Application.isPlaying)
                    Destroy(_instancedMaterial);
                else
                    DestroyImmediate(_instancedMaterial);
            }
        }

        private void EnsureSetup()
        {
            if (_targetImage == null)
            {
                _targetImage = GetComponent<Image>();
            }

            if (_targetImage == null) return;

            // Nếu chưa có material hoặc material hiện tại không phải shader FrostedGlass
            if (_targetImage.material == null || !_targetImage.material.shader.name.Equals("UI/FrostedGlassPanel"))
            {
                Shader shader = Shader.Find("UI/FrostedGlassPanel");
                if (shader != null)
                {
                    _instancedMaterial = new Material(shader)
                    {
                        name = $"{gameObject.name}_FrostedGlass_Mat"
                    };
                    _targetImage.material = _instancedMaterial;
                }
            }
            else if (_instancedMaterial == null)
            {
                _instancedMaterial = new Material(_targetImage.material)
                {
                    name = $"{gameObject.name}_FrostedGlass_Mat"
                };
                _targetImage.material = _instancedMaterial;
            }
        }

        public void ApplyProperties()
        {
            if (_targetImage == null || _targetImage.material == null) return;

            Material mat = _targetImage.material;
            if (!mat.HasProperty(PropBlurRadius)) return;

            mat.SetFloat(PropBlurRadius, blurRadius);
            mat.SetColor(PropColor, tintColor);
            mat.SetFloat(PropGlassDarken, brightnessAdjust);
            mat.SetFloat(PropFrostNoise, frostedGrain);
            mat.SetFloat(PropEdgeThickness, edgeThickness);
            mat.SetColor(PropEdgeColor, edgeGlowColor);
        }

        private void CheckCanvasMode()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas != null && canvas.renderMode == RenderMode.ScreenSpaceOverlay)
            {
                Debug.LogWarning($"[FrostedGlassPanel] Canvas '{canvas.name}' đang ở chế độ 'Screen Space - Overlay'. " +
                                 $"Để hiển thị kính mờ hậu cảnh chính xác trong URP, hãy chuyển Canvas sang 'Screen Space - Camera' và gán Main Camera!", this);
            }
        }
    }
}
