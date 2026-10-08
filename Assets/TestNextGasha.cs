using System.Collections;
using System.Security.Permissions;
using UnityEngine;

public class TestNextGasha : MonoBehaviour
{
    [SerializeField] private Animator animator;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        if (Input.GetKeyDown(KeyCode.N))
        {
            StartCoroutine(NextGashaponNormal());
        }
        else if (Input.GetKeyDown(KeyCode.M))
        {
            StartCoroutine(NextGashaponSpecial());
        }
    }
    IEnumerator NextGashaponNormal()
    {
        animator.SetTrigger("NextGashaponNormal");
        yield return new WaitForSeconds(0.5f);
        animator.SetFloat("Gashapon",1);
    }
    IEnumerator NextGashaponSpecial()
    {
        animator.SetTrigger("NextGashaponSpecial");
        yield return new WaitForSeconds(0.5f);
        animator.SetFloat("Gashapon",0);
    }
}
