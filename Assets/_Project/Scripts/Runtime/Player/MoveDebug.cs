using UnityEngine;

// Shows live camera and body values on screen. Delete after debugging.
public class MoveDebug : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod]
    static void Init() => DontDestroyOnLoad(new GameObject("MoveDebug").AddComponent<MoveDebug>().gameObject);

    void OnGUI()
    {
        var cam = Camera.main;
        if (!cam) return;
        string text = "";
        for (var t = cam.transform; t != null; t = t.parent)
            text += $"{t.name}: world {t.position} local {t.localPosition} scale {t.localScale.y:F2}\n";

        var body = cam.GetComponentInParent<CharacterController>();
        if (body)
        {
            text += $"body on={body.enabled} grounded={body.isGrounded} height={body.height:F2} velocity={body.velocity}\n";
            foreach (var script in body.GetComponents<MonoBehaviour>())
                text += $"{script.GetType().Name}={script.enabled}  ";
        }
        else text += "NO CharacterController above the camera";

        GUI.Box(new Rect(10, 90, 900, 190), "");
        GUI.Label(new Rect(20, 95, 880, 180), text);
    }
}
