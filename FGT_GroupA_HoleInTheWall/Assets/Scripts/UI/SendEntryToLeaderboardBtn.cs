using TMPro;
using UnityEngine;
using UnityEngine.UI;


[RequireComponent(typeof(Button))]
public class SendEntryToLeaderboardBtn : MonoBehaviour
{
    [SerializeField] TMP_InputField nameField = null;

    void Awake() => GetComponent<Button>().onClick.AddListener(()=>
    {
        if (!ValidateEntry())
            return;

        LeaderboardManager.SubmitScoreEvent.Invoke(nameField.text, GameManager.Instance.LastScore);
    });

    private void OnEnable()
    {
        nameField.enabled = true;
        GetComponent<Button>().interactable = true;
    }

    private bool ValidateEntry()
    {
        if (nameField == null)
            return false;

        if(string.IsNullOrEmpty(nameField.text))
            return false;

        nameField.enabled = false;
        GetComponent<Button>().interactable = false;
        return true;
    }
}
