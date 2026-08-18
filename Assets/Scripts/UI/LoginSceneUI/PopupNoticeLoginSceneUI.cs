using System.Collections;
using UnityEngine;

public class PopupNoticeLoginSceneUI : MonoBehaviour
{
    [SerializeField] private Animator animator;
    void OnEnable()
    {
        ResetPopup();
        StartCoroutine(FlowEnablePopup());
    }
    IEnumerator FlowEnablePopup()
    {
        yield return new WaitForSeconds(0.9f);
        animator.SetBool("Started", true);
        yield return new WaitForSeconds(3f);
        animator.SetBool("End", true);
        yield return new WaitForSeconds(1f);
        animator.SetBool("Ended", true);
        this.gameObject.SetActive(false);
    }
    void ResetPopup()
    {
        animator.SetBool("Started", false);
        animator.SetBool("End", false);
        animator.SetBool("Ended", false);
    }
}
