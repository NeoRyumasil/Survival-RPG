using UnityEngine;
using TMPro;

public class FloatingDamageText : MonoBehaviour
{
    public float floatSpeed = 1.4f;
    public float duration = 0.85f;

    private TMP_Text textMesh;
    private Color startColor;
    private float elapsed;

    private void Awake()
    {
        textMesh = GetComponent<TMP_Text>();
        if (TryGetComponent(out MeshRenderer meshRenderer))
        {
            meshRenderer.sortingOrder = 25; // Selalu tampil di depan background & sprite
        }
    }

    public void Setup(string message, Color color)
    {
        if (textMesh == null) textMesh = GetComponent<TMP_Text>();
        textMesh.text = message;
        textMesh.color = color;
        startColor = color;
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        transform.position += Vector3.up * (floatSpeed * Time.deltaTime);

        if (textMesh != null)
        {
            float alpha = Mathf.Lerp(1f, 0f, elapsed / duration);
            textMesh.color = new Color(startColor.r, startColor.g, startColor.b, alpha);
        }

        if (elapsed >= duration)
        {
            Destroy(gameObject);
        }
    }
}