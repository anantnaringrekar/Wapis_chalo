using UnityEngine;

// Adds footstep sounds, and hides your own head so you can look down and see your body.
[DefaultExecutionOrder(10002)]
public class HumanWalk : MonoBehaviour
{
    AudioSource source;
    AudioClip step;
    CharacterController body, lastBody;
    Vector3 lastPos;
    float travelled;
    Transform head;

    [RuntimeInitializeOnLoadMethod]
    static void Init() => DontDestroyOnLoad(new GameObject("HumanWalk").AddComponent<HumanWalk>().gameObject);

    void Awake()
    {
        source = gameObject.AddComponent<AudioSource>();
        source.spatialBlend = 0f;

        // A short, soft crunch made in code, so no audio file is needed.
        var data = new float[7000];
        float smooth = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            smooth = Mathf.Lerp(smooth, Random.Range(-1f, 1f), 0.18f);
            data[i] = smooth * Mathf.Exp(-i / 1300f) * Mathf.Min(1f, i / 150f);
        }
        step = AudioClip.Create("step", data.Length, 1, 44100, false);
        step.SetData(data, 0);
    }

    void LateUpdate()
    {
        var cam = Camera.main;
        body = cam ? cam.GetComponentInParent<CharacterController>() : null;

        if (body != lastBody)
        {
            if (head) head.localScale = Vector3.one; // give the previous character its head back
            head = null;
            if (body)
            {
                var anim = body.GetComponentInChildren<Animator>();
                if (anim && anim.isHuman) head = anim.GetBoneTransform(HumanBodyBones.Head);
                lastPos = body.transform.position;
            }
            lastBody = body;
        }

        if (!body || !body.enabled) { if (head) head.localScale = Vector3.one; return; }
        if (head) head.localScale = Vector3.zero;
        cam.nearClipPlane = 0.1f;

        Vector3 moved = body.transform.position - lastPos;
        lastPos = body.transform.position;
        moved.y = 0f;
        if (!body.isGrounded || moved.magnitude > 1f) return; // jumping or teleported

        travelled += moved.magnitude;
        float speed = moved.magnitude / Mathf.Max(Time.deltaTime, 0.0001f);
        float stride = speed > 2.2f ? 0.95f : 0.62f;
        if (travelled < stride) return;

        travelled = 0f;
        source.pitch = Random.Range(0.85f, 1.15f);
        source.PlayOneShot(step, speed > 2.2f ? 0.8f : 0.5f);
    }
}
