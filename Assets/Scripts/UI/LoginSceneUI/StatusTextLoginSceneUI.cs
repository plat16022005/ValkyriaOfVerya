using System.Collections;
using UnityEngine;

public class StatusTextLoginSceneUI : MonoBehaviour
{
    void Onable()
    {
        StartCoroutine(DisableText());
    }
    void Start()
    {
        StartCoroutine(DisableText());
    }
    IEnumerator DisableText()
    {
        yield return new WaitForSeconds(2.4f);
        this.gameObject.SetActive(false);
    }
}
