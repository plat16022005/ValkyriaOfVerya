
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class StaticBlurPanel : MonoBehaviour
{
    [Header("UI")] 
    [SerializeField] private GameObject blurPanel;
    [SerializeField] private RawImage blurBackground;

    [Header("Blur")]
    [SerializeField] private Shader blurShader;
    [SerializeField, Range(1, 5)]
    private float blurStrength = 2f;

    [SerializeField, Range(1, 6)]
    private int iterations = 3;

    [SerializeField, Range(1, 4)]
    private int downsample = 2;

    private Material blurMaterial;
    private RenderTexture blurredTexture;
    private bool isOpening;

    private void Awake()
    {
        if (blurShader != null)
            blurMaterial = new Material(blurShader);

        blurPanel.SetActive(false);
    }

    public void OpenPanel()
    {
        if (!isOpening && !blurPanel.activeSelf)
            StartCoroutine(CaptureAndBlur());
    }

    private IEnumerator CaptureAndBlur()
    {
        isOpening = true;

        // Chờ mọi camera và UI hoàn tất render
        yield return new WaitForEndOfFrame();

        if (blurMaterial == null)
        {
            Debug.LogError("Missing Blur Shader!");
            isOpening = false;
            yield break;
        }

        ReleaseTexture();

        int width = Mathf.Max(1, Screen.width / downsample);
        int height = Mathf.Max(1, Screen.height / downsample);

        // Chụp toàn bộ màn hình trước khi mở Panel
        Texture2D screenshot = new Texture2D(
            Screen.width,
            Screen.height,
            TextureFormat.RGB24,
            false
        );

        screenshot.ReadPixels(
            new Rect(0, 0, Screen.width, Screen.height),
            0, 0
        );

        screenshot.Apply();

        RenderTexture rt1 = RenderTexture.GetTemporary(
            width, height, 0, RenderTextureFormat.ARGB32
        );

        RenderTexture rt2 = RenderTexture.GetTemporary(
            width, height, 0, RenderTextureFormat.ARGB32
        );

        rt1.filterMode = FilterMode.Bilinear;
        rt2.filterMode = FilterMode.Bilinear;

        Graphics.Blit(screenshot, rt1);

        Destroy(screenshot);

        for (int i = 0; i < iterations; i++)
        {
            // Blur ngang
            blurMaterial.SetFloat("_BlurSize", blurStrength);
            blurMaterial.SetVector(
                "_Direction", new Vector4(1, 0, 0, 0)
            );

            Graphics.Blit(rt1, rt2, blurMaterial);

            // Blur dọc
            blurMaterial.SetVector(
                "_Direction", new Vector4(0, 1, 0, 0)
            );

            Graphics.Blit(rt2, rt1, blurMaterial);
        }

        blurredTexture = new RenderTexture(
            width, height, 0, RenderTextureFormat.ARGB32
        );

        blurredTexture.filterMode = FilterMode.Bilinear;
        blurredTexture.Create();

        Graphics.Blit(rt1, blurredTexture);

        RenderTexture.ReleaseTemporary(rt1);
        RenderTexture.ReleaseTemporary(rt2);

        blurBackground.texture = blurredTexture;

        // Hiển thị Panel sau khi blur hoàn tất
        blurPanel.SetActive(true);

        isOpening = false;
    }

    public void ClosePanel()
    {
        if (isOpening)
            return;

        blurPanel.SetActive(false);
        blurBackground.texture = null;
        ReleaseTexture();
    }

    private void ReleaseTexture()
    {
        if (blurredTexture != null)
        {
            blurredTexture.Release();
            Destroy(blurredTexture);
            blurredTexture = null;
        }
    }

    private void OnDestroy()
    {
        ReleaseTexture();

        if (blurMaterial != null)
            Destroy(blurMaterial);
    }
}
