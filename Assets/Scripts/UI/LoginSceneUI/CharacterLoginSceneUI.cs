using System.Collections;
using UnityEngine;

public class CharacterLoginSceneUI : MonoBehaviour
{
    [SerializeField] private Animator animator;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        StartCoroutine(StartAnimation());
    }

    // Update is called once per frame
    void Update()
    {
        
    }
    IEnumerator StartAnimation()
    {
        yield return new WaitForSeconds(2f);
        animator.SetBool("Started", true);
    }
}
