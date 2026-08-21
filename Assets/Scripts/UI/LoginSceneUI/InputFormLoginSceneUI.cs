using System.Collections;
using UnityEngine;
using TMPro;

public class InputFormLoginSceneUI : MonoBehaviour
{
    [SerializeField] private Animator animator;
    [SerializeField] private TextMeshProUGUI statusText;

    private void OnEnable()
    {
        ClearInputs();
        ResetAnimator();
        StartCoroutine(StartAnimation());
    }

    private void OnDisable()
    {
        StopAllCoroutines();
    }

    public void ClearInputs()
    {
        TMP_InputField[] inputs = GetComponentsInChildren<TMP_InputField>(true);
        foreach (TMP_InputField input in inputs)
        {
            if (input != null) input.text = string.Empty;
        }
        statusText.text = string.Empty;
    }

    public void ResetAnimator()
    {
        if (animator == null) return;
        animator.SetBool("Started", false);
        animator.SetBool("End", false);
        animator.Rebind();
        animator.Update(0f);
    }

    private IEnumerator StartAnimation()
    {
        yield return new WaitForSeconds(0.5f);
        if (animator != null)
        {
            animator.SetBool("Started", true);
        }
    }

    /// <summary>
    /// Gọi hàm này khi muốn ẩn Form bằng animation đóng thay vì gọi SetActive(false) trực tiếp.
    /// </summary>
    public void HideFormWithAnimation(System.Action onComplete = null)
    {
        StartCoroutine(EndAnimationRoutine(onComplete));
    }

    private IEnumerator EndAnimationRoutine(System.Action onComplete)
    {
        if (animator != null)
        {
            animator.SetBool("End", true);
        }
        yield return new WaitForSeconds(0.5f);
        gameObject.SetActive(false);
        onComplete?.Invoke();
    }
}
