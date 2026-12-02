using System.Runtime.CompilerServices;
using UnityEngine;

namespace MushroomSurvival.ClientUI
{
    /// <summary>
    /// 스킨의 외모를 모델 Renderer에 입힙니다. Material override가 있으면 교체하고, 아직 에셋이 없는 스킨은 tint
    /// 색으로 구분합니다. Material 복사본은 만들지 않습니다.
    /// </summary>
    public static class ClientSkinAppearance
    {
        private static readonly ConditionalWeakTable<Renderer, Material[]> Originals =
            new ConditionalWeakTable<Renderer, Material[]>();
        private static MaterialPropertyBlock block;

        // renderers의 순서는 스킨 override의 Renderer 키("이름_순번")를 정합니다. skin이 없으면 원래 모습으로 돌립니다.
        public static void Apply(Renderer[] renderers, ClientCosmeticDefinition skin)
        {
            if (renderers == null) return;
            if (block == null) block = new MaterialPropertyBlock();
            for (var i = 0; i < renderers.Length; i++)
            {
                var target = renderers[i];
                if (target == null) continue;
                var original = Originals.GetValue(target, renderer => renderer.sharedMaterials);
                target.sharedMaterials = Override(skin, $"{target.name}_{i}") ?? original;

                if (skin == null || skin.tint.a <= 0f)
                {
                    target.SetPropertyBlock(null);
                    continue;
                }
                block.Clear();
                // tint만 있는 임시 스킨은 원래 텍스처가 어두워도 색이 보이도록 흰 바탕에 칠합니다.
                if (skin.materialOverrides == null || skin.materialOverrides.Length == 0)
                {
                    block.SetTexture("_BaseMap", Texture2D.whiteTexture);
                    block.SetTexture("_MainTex", Texture2D.whiteTexture);
                }
                block.SetColor("_BaseColor", skin.tint);
                block.SetColor("_Color", skin.tint);
                target.SetPropertyBlock(block);
            }
        }

        private static Material[] Override(ClientCosmeticDefinition skin, string rendererKey)
        {
            if (skin?.materialOverrides == null) return null;
            foreach (var entry in skin.materialOverrides)
                if (entry != null && entry.rendererKey == rendererKey && entry.materials != null && entry.materials.Length > 0)
                    return entry.materials;
            return null;
        }
    }
}
