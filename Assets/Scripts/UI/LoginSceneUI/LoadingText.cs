using UnityEngine;
using TMPro;
using System.Collections;

public class LoadingText : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI textLoading;
    private Coroutine waitingGetData;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        if (textLoading == null)
        {
            textLoading = GetComponent<TextMeshProUGUI> ();
        }
    }
    void OnEnable()
    {
        waitingGetData = StartCoroutine(ChangeText());
    }
    void OnDisable()
    {
        if (waitingGetData != null)
        {
            StopCoroutine(waitingGetData);
            waitingGetData = null;
        }
    }


    // Update is called once per frame
    void Update()
    {
        
    }
    IEnumerator ChangeText()
    {
        while (true)
        {
            textLoading.text = "...LOADING";
            yield return new WaitForSeconds(0.5f);
            textLoading.text = "LOADING";
            yield return new WaitForSeconds(0.5f);
            textLoading.text = ".LOADING";
            yield return new WaitForSeconds(0.5f);
            textLoading.text = "..LOADING";  
            yield return new WaitForSeconds(0.5f);          
        }
    }
}
