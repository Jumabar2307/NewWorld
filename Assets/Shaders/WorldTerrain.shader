// NewWorld - Shader del terreno estilo WorldBox.
// De lejos: color plano por celda (idéntico a la paleta).
// De cerca: patrón pixel art del atlas multiplicado sobre el color de la celda,
// con agua que fluye/destella y praderas/arboledas mecidas por ráfagas de viento.
Shader "NewWorld/WorldTerrain"
{
    Properties
    {
        [PerRendererData] _MainTex ("Cell Colors (runtime)", 2D) = "white" {}
        [NoScaleOffset] _CellData ("Cell Data R=atlas G=anim (runtime)", 2D) = "black" {}
        [NoScaleOffset] _DetailAtlas ("Detail Atlas (R=sombra G=viento B=destello)", 2D) = "gray" {}
        _GridSize ("Grid Size (runtime)", Vector) = (256, 256, 0, 0)

        [Header(Atlas Layout)]
        _AtlasTiles ("Atlas Tiles Per Row", Float) = 4
        _TileTexels ("Texels Per Tile", Float) = 32
        _TexelsPerCell ("Texels Per Cell", Float) = 8

        [Header(Zoom Fade)]
        _DetailFadeStart ("Detail Fade Start (px por celda)", Float) = 4.5
        _DetailFadeEnd ("Detail Fade End (px por celda)", Float) = 10
        _DetailStrength ("Detail Strength", Range(0, 1)) = 1
        _EdgeBlend ("Edge Connection", Range(0, 1)) = 0.85

        [Header(Animation)]
        _WaterSpeed ("Water Drift (texels/s)", Float) = 1.6
        _WindSpeed ("Wind Gust Speed", Float) = 2.2
        _WindStrength ("Wind Strength", Range(0, 1)) = 1
        _TwinkleStrength ("Twinkle Strength", Range(0, 1)) = 0.35

        _Color ("Tint", Color) = (1, 1, 1, 1)
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1, 1, 1, 1)
        [HideInInspector] _Flip ("Flip", Vector) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "False"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            sampler2D _MainTex;
            sampler2D _CellData;
            sampler2D _DetailAtlas;
            float4 _GridSize;
            float _AtlasTiles;
            float _TileTexels;
            float _TexelsPerCell;
            float _DetailFadeStart;
            float _DetailFadeEnd;
            float _DetailStrength;
            float _EdgeBlend;
            float _WaterSpeed;
            float _WindSpeed;
            float _WindStrength;
            float _TwinkleStrength;
            fixed4 _Color;
            fixed4 _RendererColor;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color * _RendererColor;
                return o;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            // Lee un texel exacto (sin filtrado) del patrón 'tileIndex', repitiéndolo sin costuras.
            float4 SampleDetail(float tileIndex, float2 texel)
            {
                float2 local = texel - _TileTexels * floor(texel / _TileTexels);
                float col = tileIndex - _AtlasTiles * floor(tileIndex / _AtlasTiles);
                float row = floor(tileIndex / _AtlasTiles);
                float atlasSize = _AtlasTiles * _TileTexels;
                float2 atlasUV = (float2(col, row) * _TileTexels + local + 0.5) / atlasSize;
                return tex2Dlod(_DetailAtlas, float4(atlasUV, 0, 0));
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 cellPos = i.uv * _GridSize.xy;
                fixed4 baseCol = tex2D(_MainTex, i.uv);
                float4 cellData = tex2D(_CellData, i.uv);

                // Píxeles de pantalla por celda: decide cuánto detalle se ve según el zoom.
                float2 fw = fwidth(cellPos);
                float pxPerCell = 1.0 / max(max(fw.x, fw.y), 1e-5);
                float detail = saturate((pxPerCell - _DetailFadeStart) / max(_DetailFadeEnd - _DetailFadeStart, 0.001));
                detail *= _DetailStrength;

                float3 rgb = baseCol.rgb;

                if (detail > 0.001)
                {
                    float tileIndex = floor(cellData.r * 255.0 + 0.5);
                    float mode = floor(cellData.g * 255.0 + 0.5);
                    float3 effBaseCol = baseCol.rgb;

                    float2 texel = floor(cellPos * _TexelsPerCell);
                    float2 cell = floor(cellPos);

                    // Conexión pixel art entre celdas vecinas (rompe el corte recto y suaviza esquinas).
                    if (_EdgeBlend > 0.001)
                    {
                        float2 localT = texel - cell * _TexelsPerCell;
                        float halfT = _TexelsPerCell * 0.5;
                        float sx = localT.x < halfT ? -1.0 : 1.0;
                        float sy = localT.y < halfT ? -1.0 : 1.0;
                        float dx = localT.x < halfT ? localT.x : (_TexelsPerCell - 1.0 - localT.x);
                        float dy = localT.y < halfT ? localT.y : (_TexelsPerCell - 1.0 - localT.y);

                        if (dx < 2.0 || dy < 2.0)
                        {
                            float2 cellH = clamp(cell + float2(sx, 0.0), float2(0.0, 0.0), _GridSize.xy - 1.0);
                            float2 cellV = clamp(cell + float2(0.0, sy), float2(0.0, 0.0), _GridSize.xy - 1.0);
                            float2 uvH = (cellH + 0.5) / _GridSize.xy;
                            float2 uvV = (cellV + 0.5) / _GridSize.xy;

                            float4 dataH = tex2Dlod(_CellData, float4(uvH, 0, 0));
                            float4 dataV = tex2Dlod(_CellData, float4(uvV, 0, 0));
                            float tileH = floor(dataH.r * 255.0 + 0.5);
                            float tileV = floor(dataV.r * 255.0 + 0.5);
                            bool diffH = abs(tileH - tileIndex) > 0.5;
                            bool diffV = abs(tileV - tileIndex) > 0.5;

                            float edgeDist = 99.0;
                            float2 nbUV = i.uv;
                            float4 nbData = cellData;
                            float nbTile = tileIndex;
                            bool isOuterCorner = false;

                            if (diffH && diffV && dx < 2.0 && dy < 2.0)
                            {
                                // Esquina convexa: redondea suavemente la punta de 90 grados.
                                bool pickH = dx <= dy;
                                edgeDist = min(dx, dy);
                                nbUV = pickH ? uvH : uvV;
                                nbData = pickH ? dataH : dataV;
                                nbTile = pickH ? tileH : tileV;
                                isOuterCorner = (dx + dy) <= 1.0;
                            }
                            else if (diffH && dx < 2.0 && (!diffV || dx <= dy))
                            {
                                edgeDist = dx;
                                nbUV = uvH;
                                nbData = dataH;
                                nbTile = tileH;
                            }
                            else if (diffV && dy < 2.0)
                            {
                                edgeDist = dy;
                                nbUV = uvV;
                                nbData = dataV;
                                nbTile = tileV;
                            }

                            if (edgeDist < 2.0)
                            {
                                float3 nbCol = tex2Dlod(_MainTex, float4(nbUV, 0, 0)).rgb;
                                float h = Hash21(texel * 1.37 + float2(tileIndex, nbTile) * 0.13);
                                // Prioridad ligera: biomas/vegetación y terrenos más altos tienden a solapar un poco más.
                                float bias = nbTile > tileIndex ? 0.08 : -0.04;
                                float swapChance = edgeDist < 0.5 ? (0.44 + bias) : (0.14 + bias * 0.5);
                                swapChance *= _EdgeBlend;

                                if (isOuterCorner || h < swapChance)
                                {
                                    // Este texel adopta el vecino (borde dentado pixel art).
                                    tileIndex = nbTile;
                                    mode = floor(nbData.g * 255.0 + 0.5);
                                    effBaseCol = lerp(nbCol, baseCol.rgb, 0.18);
                                }
                                else if (edgeDist < 0.5)
                                {
                                    // Suavizado sutil en el borde restante para quitar el corte brusco.
                                    effBaseCol = lerp(baseCol.rgb, nbCol, 0.30 * _EdgeBlend);
                                }
                            }
                        }
                    }

                    float2 texelPos = (texel + 0.5) / _TexelsPerCell; // en unidades de celda
                    float t = _Time.y;

                    float2 sampledTexel = texel;
                    float4 d;
                    float mult;

                    if (mode > 0.5 && mode < 1.5)
                    {
                        // AGUA: deriva horizontal por pasos enteros + ondulación por filas.
                        float wobble = floor(sin(texel.y * 0.55 + t * 1.7) * 1.5 + 0.5);
                        sampledTexel = texel + float2(floor(t * _WaterSpeed) + wobble, 0.0);
                        d = SampleDetail(tileIndex, sampledTexel);
                        mult = d.r * 2.0;
                    }
                    else if (mode > 1.5)
                    {
                        // HIERBA (biomas): ráfagas de viento que barren el mapa.
                        float2 windDir = normalize(float2(1.0, 0.45));
                        float wave = sin(dot(texelPos, windDir) * 0.16 - t * _WindSpeed);
                        float patchy = 0.55 + 0.45 * sin(dot(texelPos, float2(-0.45, 1.0)) * 0.05 + t * 0.35);
                        float gust = saturate((wave * patchy - 0.45) / 0.4) * _WindStrength;
                        gust = floor(gust * 4.0) / 4.0; // bandas pixeladas

                        float4 orig = SampleDetail(tileIndex, texel);
                        d = orig;
                        if (gust > 0.25)
                        {
                            // Las puntas (G) se inclinan 1 texel a favor del viento.
                            float4 shifted = SampleDetail(tileIndex, texel - float2(1.0, 0.0));
                            if (shifted.g > 0.5)
                            {
                                d = shifted;
                                sampledTexel = texel - float2(1.0, 0.0);
                            }
                            else if (orig.g > 0.5)
                            {
                                d = float4(0.5, 0.0, 0.0, 1.0);
                            }
                        }

                        mult = d.r * 2.0;
                        mult *= 1.0 + gust * 0.13;
                    }
                    else
                    {
                        d = SampleDetail(tileIndex, texel);
                        mult = d.r * 2.0;
                    }

                    // Destellos (B): reflejos en el agua, purpurina de nieve, chispas mágicas.
                    float twinkle = step(0.8, Hash21(sampledTexel + floor(t * 3.0) * 17.0));
                    mult += d.b * twinkle * _TwinkleStrength;

                    #ifndef UNITY_COLORSPACE_GAMMA
                    mult = pow(max(mult, 0.0), 2.2);
                    #endif

                    rgb = lerp(baseCol.rgb, saturate(effBaseCol * mult), detail);
                }

                fixed4 col = fixed4(rgb, baseCol.a);
                col *= i.color;
                return col;
            }
            ENDCG
        }
    }

    Fallback "Sprites/Default"
}
