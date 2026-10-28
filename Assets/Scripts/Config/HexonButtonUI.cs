using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Image))]
public class HexonButtonUI : MonoBehaviour
{
    [Range(0f, 1f)]
    public float alphaThreshold = 0.1f;

    void Awake()
    {
        Image image = GetComponent<Image>();
        image.alphaHitTestMinimumThreshold = alphaThreshold;
    }
}