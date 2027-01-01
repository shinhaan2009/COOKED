using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 카메라 화면 위에 만화의 펜 선을 긋는다. 물체의 윤곽과 꺾인 모서리에 선이 생기고, 멀수록 옅어진다.
/// 끄려면 인스펙터에서 이 컴포넌트를 끄거나 Strength를 0으로 한다.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(Camera))]
public class InkLines : MonoBehaviour
{
    [SerializeField] Shader shader;
    [Tooltip("선의 진하기. 0이면 선이 없다.")]
    [Range(0f, 1f)] public float strength = 0.7f;
    [Tooltip("선의 굵기. 세로 1080 화면의 픽셀 수.")]
    [Range(0.5f, 4f)] public float thickness = 1.3f;
    [Tooltip("꺾인 모서리의 선. 윤곽선에 곱한다.")]
    [Range(0f, 1f)] public float creases = 0.55f;
    [Tooltip("그늘에 긋는 빗금의 진하기.")]
    [Range(0f, 1f)] public float hatching = 0.18f;
    [Tooltip("이 거리(m)부터 선이 옅어지고, 두 번째 거리에서 가장 옅다.")]
    public Vector2 fade = new Vector2(12f, 90f);
    public Color ink = new Color(0.12f, 0.07f, 0.13f);

    static readonly int InkId = Shader.PropertyToID("_InkColor");
    static readonly int ShapeId = Shader.PropertyToID("_InkShape");
    static readonly int FadeId = Shader.PropertyToID("_InkFade");

    Camera cam;
    Material material;
    InkPass pass;

    void OnEnable()
    {
        cam = GetComponent<Camera>();
        RenderPipelineManager.beginCameraRendering += OnBeginCamera;
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
        CoreUtils.Destroy(material);
        material = null;
    }

    void OnBeginCamera(ScriptableRenderContext context, Camera rendering)
    {
        if (rendering != cam || strength <= 0f || shader == null) return;
        if (material == null) material = CoreUtils.CreateEngineMaterial(shader);
        if (pass == null) pass = new InkPass();

        material.SetColor(InkId, new Color(ink.r, ink.g, ink.b, strength));
        material.SetVector(ShapeId, new Vector4(thickness, creases, hatching, 0f));
        material.SetVector(FadeId, new Vector4(fade.x, Mathf.Max(fade.y, fade.x + 0.1f), 0f, 0f));
        pass.material = material;
        cam.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(pass);
    }

    class InkPass : ScriptableRenderPass
    {
        public Material material;

        class PassData
        {
            public TextureHandle source;
            public Material material;
        }

        public InkPass()
        {
            renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
            requiresIntermediateTexture = true;
            ConfigureInput(ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal);
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            var resources = frame.Get<UniversalResourceData>();
            if (resources.isActiveTargetBackBuffer || !resources.cameraDepthTexture.IsValid() || !resources.cameraNormalsTexture.IsValid()) return;

            TextureHandle source = resources.activeColorTexture;
            var desc = graph.GetTextureDesc(source);
            desc.name = "_InkLines";
            desc.clearBuffer = false;
            TextureHandle target = graph.CreateTexture(desc);

            using (var builder = graph.AddRasterRenderPass<PassData>("Ink lines", out var data))
            {
                data.source = source;
                data.material = material;
                builder.UseTexture(source);
                builder.UseTexture(resources.cameraDepthTexture);
                builder.UseTexture(resources.cameraNormalsTexture);
                builder.UseAllGlobalTextures(true);
                builder.SetRenderAttachment(target, 0);
                builder.SetRenderFunc((PassData d, RasterGraphContext c) =>
                    Blitter.BlitTexture(c.cmd, d.source, new Vector4(1f, 1f, 0f, 0f), d.material, 0));
            }
            resources.cameraColor = target;
        }
    }
}
