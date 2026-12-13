using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class SelectArenaBtn : MonoBehaviour
{
    [SerializeField] private int arenaBuildIndex = -1;

    public int ArenaBuildIndex => arenaBuildIndex;
}
