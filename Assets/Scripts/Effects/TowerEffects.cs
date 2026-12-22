using System.Collections;
using UnityEngine;

// All the visual feedback of one tower: placing animation, recoil and muzzle flash when it fires,
// upgrade animation and the extra parts / brighter glow of higher levels.
// Tower.cs calls OnPlaced, OnFire and OnUpgrade. The tower works without this component too.
public class TowerEffects : MonoBehaviour
{
    [SerializeField] Transform visualRoot;            // everything that can be scaled without changing the range
    [SerializeField] Transform head;
    [SerializeField] ParticleSystem muzzleFlash;
    [SerializeField] ParticleSystem placeBurst;
    [SerializeField] ParticleSystem upgradeBurst;
    [SerializeField] Renderer[] glowRenderers;        // parts that glow with the tower's colour
    [SerializeField] GameObject[] levelParts;         // [0] appears at level 2, [1] at level 3
    [SerializeField] float recoilDistance = 0.14f;
    [SerializeField] float recoilRecovery = 9f;

    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    MaterialPropertyBlock block;
    Color[] baseEmission;
    Vector3 headRest;
    float recoil;

    void Awake()
    {
        block = new MaterialPropertyBlock();
        if (head != null) headRest = head.localPosition;

        if (glowRenderers != null)
        {
            baseEmission = new Color[glowRenderers.Length];
            for (int i = 0; i < glowRenderers.Length; i++)
            {
                Material m = glowRenderers[i] != null ? glowRenderers[i].sharedMaterial : null;
                baseEmission[i] = m != null && m.HasProperty(EmissionId) ? m.GetColor(EmissionId) : Color.black;
            }
        }
        if (levelParts != null)
            foreach (GameObject part in levelParts)
                if (part != null) part.SetActive(false);
    }

    public void OnPlaced()
    {
        if (placeBurst != null) placeBurst.Play();
        if (visualRoot != null) StartCoroutine(PopRoutine(0.01f, 1.12f, 0.35f));
    }

    public void OnFire()
    {
        recoil = 1f;
        if (muzzleFlash != null) muzzleFlash.Play();
    }

    public void OnUpgrade(int level)
    {
        if (upgradeBurst != null) upgradeBurst.Play();
        if (visualRoot != null) StartCoroutine(PopRoutine(1f, 1.28f, 0.4f));

        // higher levels: extra parts and a brighter glow
        if (levelParts != null)
            for (int i = 0; i < levelParts.Length; i++)
                if (levelParts[i] != null) levelParts[i].SetActive(level >= i + 2);

        if (glowRenderers == null || baseEmission == null) return;
        float boost = 1f + 0.55f * (level - 1);
        for (int i = 0; i < glowRenderers.Length; i++)
        {
            if (glowRenderers[i] == null) continue;
            glowRenderers[i].GetPropertyBlock(block);
            block.SetColor(EmissionId, baseEmission[i] * boost);
            glowRenderers[i].SetPropertyBlock(block);
        }
    }

    void LateUpdate()
    {
        if (head == null || recoil <= 0f) return;
        recoil = Mathf.MoveTowards(recoil, 0f, recoilRecovery * Time.deltaTime);

        // push the head back along the way it points
        Vector3 back = -head.parent.InverseTransformDirection(head.forward);
        head.localPosition = headRest + back * (recoilDistance * recoil);
        if (recoil <= 0f) head.localPosition = headRest;
    }

    // Scale from "from" to "peak" and settle at 1.
    IEnumerator PopRoutine(float from, float peak, float duration)
    {
        float time = 0f;
        while (time < duration)
        {
            time += Time.deltaTime;
            float t = Mathf.Clamp01(time / duration);
            float scale = t < 0.6f ? Mathf.Lerp(from, peak, t / 0.6f) : Mathf.Lerp(peak, 1f, (t - 0.6f) / 0.4f);
            visualRoot.localScale = Vector3.one * Mathf.Max(0.01f, scale);
            yield return null;
        }
        visualRoot.localScale = Vector3.one;
    }
}
