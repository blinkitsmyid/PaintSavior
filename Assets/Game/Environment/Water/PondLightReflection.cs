using UnityEngine;

[ExecuteAlways, RequireComponent(typeof(Light))]
public sealed class PondLightReflection : MonoBehaviour
{
    [SerializeField] private Renderer water;
    private MaterialPropertyBlock block;

    private void LateUpdate()
    {
        if (!water) return;
        var source = GetComponent<Light>();
        block ??= new MaterialPropertyBlock();
        water.GetPropertyBlock(block);
        Vector3 p = transform.position;
        block.SetVector("_PondLightPosition", new Vector4(p.x, p.y, p.z, source.range));
        Color color = source.color.linear * (source.enabled ? source.intensity : 0f);
        block.SetColor("_PondLightRadiance", color);
        water.SetPropertyBlock(block);
    }

    private void OnDisable()
    {
        if (!water || block == null) return;
        water.GetPropertyBlock(block);
        block.SetColor("_PondLightRadiance", Color.black);
        water.SetPropertyBlock(block);
    }
}
