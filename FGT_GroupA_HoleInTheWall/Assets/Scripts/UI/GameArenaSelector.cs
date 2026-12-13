using UnityEngine;
using UnityEngine.UI;

public class GameArenaSelector : MonoBehaviour
{
    [SerializeField] private int initialSelectedIndex;
    [SerializeField, Range(0f, 1f)] private float unselectedOpacity = 0.45f;

    private SelectArenaBtn[] arenaItems;
    private int selectedIndex = -1;

    private void Awake()
    {
        arenaItems = GetComponentsInChildren<SelectArenaBtn>(true);
        if (arenaItems.Length == 0)
            Debug.LogError("GameArenaSelector has no arena buttons assigned beneath it.", this);

        for (int i = 0; i < arenaItems.Length; i++)
        {
            int itemIndex = i;
            Button button = arenaItems[i].GetComponent<Button>();
            if (button == null)
            {
                Debug.LogError($"Arena item '{arenaItems[i].name}' requires a Button component.", arenaItems[i]);
                continue;
            }

            button.onClick.AddListener(() => SelectArena(itemIndex));
        }
    }

    private void Start()
    {
        if (arenaItems.Length == 0)
            return;

        SelectArena(Mathf.Clamp(initialSelectedIndex, 0, arenaItems.Length - 1), true);
    }

    public void SelectArena(int index)
    {
        SelectArena(index, false);
    }

    private void SelectArena(int index, bool notifyIfAlreadySelected)
    {
        if (index < 0 || index >= arenaItems.Length)
        {
            Debug.LogWarning($"Arena index {index} is outside the configured range.", this);
            return;
        }

        if (selectedIndex == index && !notifyIfAlreadySelected)
            return;

        selectedIndex = index;
        for (int i = 0; i < arenaItems.Length; i++)
        {
            CanvasGroup canvasGroup = arenaItems[i].GetComponent<CanvasGroup>();
            if (canvasGroup == null)
                canvasGroup = arenaItems[i].gameObject.AddComponent<CanvasGroup>();

            canvasGroup.alpha = i == selectedIndex ? 1f : unselectedOpacity;
        }

        int buildIndex = arenaItems[selectedIndex].ArenaBuildIndex;
        if (buildIndex < 0)
        {
            Debug.LogError($"Arena item '{arenaItems[selectedIndex].name}' has no valid scene build index configured.", arenaItems[selectedIndex]);
            return;
        }

        GameManager.ChangeMapEvent.Invoke(buildIndex);
    }
}
