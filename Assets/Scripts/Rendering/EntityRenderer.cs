using System.Collections.Generic;
using NewWorld.Data;
using NewWorld.Simulation;
using UnityEngine;
using UnityEngine.Rendering;

namespace NewWorld.Rendering
{
    /// <summary>
    /// Renderizador pixel-art en 1 solo Draw Call para animales, humanos (con túnica del color
    /// de su aldea), hogueras animadas y cabañas de ramas y paja.
    /// Carga directamente Assets/Art/Entities/entities_atlas.png (editable por Mani).
    /// </summary>
    public class EntityRenderer : MonoBehaviour
    {
        private struct DrawItem
        {
            public float sortY;
            public float centerX;
            public float baseY;
            public float width;
            public float height;
            public int atlasSlot;
            public bool flipX;
            public Color32 tint;
        }

        [SerializeField] private Texture2D entityAtlas;

        private WorldEntityManager _entityManager;
        private GameObject _layerObject;
        private MeshFilter _meshFilter;
        private MeshRenderer _meshRenderer;
        private Mesh _mesh;
        private Texture2D _fallbackAtlas;
        private Material _material;

        private readonly List<DrawItem> _drawItems = new List<DrawItem>(512);
        private readonly List<Vector3> _vertices = new List<Vector3>(2048);
        private readonly List<Vector2> _uvs = new List<Vector2>(2048);
        private readonly List<Color32> _colors = new List<Color32>(2048);
        private readonly List<int> _triangles = new List<int>(3072);
        private int[] _territoryOwnerBuffer;

        public bool ShowTerritories { get; set; }

        private static readonly Color32 White = new Color32(255, 255, 255, 255);
        private static readonly Color32 HurtTint = new Color32(255, 130, 130, 255);
        private static readonly Color32 DefaultTunic = new Color32(84, 152, 224, 255);

        private static readonly Color32[] SkinTones =
        {
            new Color32(246, 206, 172, 255),
            new Color32(232, 184, 138, 255),
            new Color32(198, 146, 102, 255),
            new Color32(146, 98, 64, 255)
        };

        private static readonly Color32[] HairColors =
        {
            new Color32(106, 66, 36, 255),
            new Color32(226, 186, 86, 255),
            new Color32(186, 78, 38, 255),
            new Color32(42, 38, 46, 255),
            new Color32(154, 106, 60, 255)
        };

        private static readonly Color32 ElderHairColor = new Color32(218, 222, 232, 255);

        public void Initialize(WorldEntityManager entityManager)
        {
            _entityManager = entityManager;
            EnsureLayerAndResources();
        }

        private void LateUpdate()
        {
            if (_entityManager == null || _mesh == null)
            {
                return;
            }

            RebuildFrameMesh();
        }

        private void RebuildFrameMesh()
        {
            _drawItems.Clear();

            float visTime = _entityManager.VisualTime;
            int fireFrame = ((int)(visTime * 5f) & 1) == 0 ? EntityArtLayout.CampfireFrame0 : EntityArtLayout.CampfireFrame1;

            // 0a. Superposición opcional de Territorios por aldea (con color y borde nítido)
            NewWorld.Core.WorldGrid grid = _entityManager.Grid;
            if (ShowTerritories && grid != null && _entityManager.Villages.Count > 0)
            {
                AppendTerritoryOverlay(grid);
            }

            // 0b. Caminos de aldea (se dibujan primero en el suelo, debajo de edificios y criaturas)
            if (grid != null)
            {
                int w = grid.Width;
                int h = grid.Height;
                for (int y = 0; y < h; y++)
                {
                    int row = y * w;
                    for (int x = 0; x < w; x++)
                    {
                        if (grid.HasRoad(row + x))
                        {
                            _drawItems.Add(new DrawItem
                            {
                                sortY = 100000f,
                                centerX = x + 0.5f,
                                baseY = y - 0.02f,
                                width = 1.06f,
                                height = 1.06f,
                                atlasSlot = EntityArtLayout.RoadTile,
                                flipX = ((x + y) & 1) == 1,
                                tint = White
                            });
                        }
                    }
                }
            }

            // 1. Edificios (Hoguera, Casas Pequeña/Mediana/Grande y Establos de Vacas/Gallinas)
            IReadOnlyList<WorldBuilding> buildings = _entityManager.Buildings;
            for (int i = 0; i < buildings.Count; i++)
            {
                WorldBuilding b = buildings[i];
                float cx = b.tileX + 0.5f;
                float by = b.tileY + 0.12f;

                if (b.type == BuildingType.Campfire)
                {
                    _drawItems.Add(new DrawItem
                    {
                        sortY = by,
                        centerX = cx,
                        baseY = by,
                        width = 1.45f,
                        height = 1.45f,
                        atlasSlot = fireFrame,
                        flipX = false,
                        tint = White
                    });
                }
                else
                {
                    int slot = ResolveBuildingSlot(b, fireFrame);
                    float size = ResolveBuildingSize(b);
                    _drawItems.Add(new DrawItem
                    {
                        sortY = by,
                        centerX = cx,
                        baseY = by,
                        width = size,
                        height = size,
                        atlasSlot = slot,
                        flipX = false,
                        tint = White
                    });

                    if (b.isComplete && (b.IsHouse || b.type == BuildingType.Castle))
                    {
                        VillageData v = _entityManager.FindVillage(b.villageId);
                        Color32 bannerCol = v != null ? v.bannerColor : DefaultTunic;
                        _drawItems.Add(new DrawItem
                        {
                            sortY = by - 0.001f,
                            centerX = cx,
                            baseY = by,
                            width = size,
                            height = size,
                            atlasSlot = EntityArtLayout.BannerFlagMask,
                            flipX = false,
                            tint = bannerCol
                        });
                    }
                }
            }

            // 2. Animales y Humanos
            IReadOnlyList<WorldEntity> entities = _entityManager.Entities;
            for (int i = 0; i < entities.Count; i++)
            {
                WorldEntity e = entities[i];
                if (!e.IsAlive) continue;

                bool isMoving = (e.vx * e.vx + e.vy * e.vy) > 0.04f;
                int stepFrame = isMoving && (((int)e.animPhase & 1) == 1) ? 1 : 0;
                float bob = isMoving ? Mathf.Abs(Mathf.Sin(e.animPhase * 1.5f)) * 0.10f : 0f;
                Color32 baseTint = e.hurtFlashTimer > 0f ? HurtTint : White;

                switch (e.species)
                {
                    case EntitySpecies.Chicken:
                        _drawItems.Add(new DrawItem
                        {
                            sortY = e.y,
                            centerX = e.x,
                            baseY = e.y - 0.15f + bob,
                            width = 1.05f,
                            height = 1.05f,
                            atlasSlot = EntityArtLayout.ChickenIdle + stepFrame,
                            flipX = e.facingLeft,
                            tint = baseTint
                        });
                        break;

                    case EntitySpecies.Cow:
                        _drawItems.Add(new DrawItem
                        {
                            sortY = e.y,
                            centerX = e.x,
                            baseY = e.y - 0.2f + bob,
                            width = 1.50f,
                            height = 1.45f,
                            atlasSlot = EntityArtLayout.CowIdle + stepFrame,
                            flipX = e.facingLeft,
                            tint = baseTint
                        });
                        break;

                    case EntitySpecies.Wolf:
                        _drawItems.Add(new DrawItem
                        {
                            sortY = e.y,
                            centerX = e.x,
                            baseY = e.y - 0.18f + bob,
                            width = 1.38f,
                            height = 1.32f,
                            atlasSlot = EntityArtLayout.WolfIdle + stepFrame,
                            flipX = e.facingLeft,
                            tint = baseTint
                        });
                        break;

                    case EntitySpecies.Human:
                        float scale = e.IsAdult ? (e.isFemale ? 1.26f : 1.34f) : 0.94f;
                        float hScale = scale * 1.08f;
                        float baseY = e.y - 0.18f + bob;
                        VillageData v = _entityManager.FindVillage(e.villageId);
                        Color32 villageCol = v != null ? v.bannerColor : DefaultTunic;

                        // Variación individual sutil de tono en la ropa manteniendo el color de la aldea
                        Color32 outfitCol = e.hurtFlashTimer > 0f
                            ? HurtTint
                            : VaryColor(villageCol, e.id);
                        Color32 skinCol = e.hurtFlashTimer > 0f
                            ? HurtTint
                            : SkinTones[e.skinTone % SkinTones.Length];
                        Color32 hairCol = e.hurtFlashTimer > 0f
                            ? HurtTint
                            : (e.age >= 55f ? ElderHairColor : HairColors[e.hairColor % HairColors.Length]);

                        int outfitSlot = e.outfitStyle switch
                        {
                            1 => EntityArtLayout.OutfitDressIdle + stepFrame,
                            2 => EntityArtLayout.OutfitVestIdle + stepFrame,
                            _ => EntityArtLayout.OutfitTunicIdle + stepFrame
                        };

                        int hairSlot = EntityArtLayout.HairShort + (e.hairStyle % 4);

                        // 1) Cuerpo / Piel
                        _drawItems.Add(new DrawItem
                        {
                            sortY = e.y,
                            centerX = e.x,
                            baseY = baseY,
                            width = scale,
                            height = hScale,
                            atlasSlot = EntityArtLayout.HumanSkinIdle + stepFrame,
                            flipX = e.facingLeft,
                            tint = skinCol
                        });

                        // 2) Ropaje (Túnica, Vestido o Chaleco)
                        _drawItems.Add(new DrawItem
                        {
                            sortY = e.y - 0.001f,
                            centerX = e.x,
                            baseY = baseY,
                            width = scale,
                            height = hScale,
                            atlasSlot = outfitSlot,
                            flipX = e.facingLeft,
                            tint = outfitCol
                        });

                        // 3) Peinado (4 estilos, canoso en ancianos)
                        _drawItems.Add(new DrawItem
                        {
                            sortY = e.y - 0.002f,
                            centerX = e.x,
                            baseY = baseY + (stepFrame == 1 ? 0.04f : 0f),
                            width = scale,
                            height = hScale,
                            atlasSlot = hairSlot,
                            flipX = e.facingLeft,
                            tint = hairCol
                        });

                        // 4) Armadura (Hierro del Castillo o Cobre de la Forja)
                        if (e.hasIronArmor || e.hasCopperArmor)
                        {
                            _drawItems.Add(new DrawItem
                            {
                                sortY = e.y - 0.003f,
                                centerX = e.x,
                                baseY = baseY,
                                width = scale,
                                height = hScale,
                                atlasSlot = e.hasIronArmor ? EntityArtLayout.IronArmorOverlay : EntityArtLayout.CopperArmorOverlay,
                                flipX = e.facingLeft,
                                tint = baseTint
                            });
                        }

                        // 5) Espada (Hierro del Castillo o Cobre de la Forja)
                        if (e.hasIronWeapon || e.hasCopperWeapon)
                        {
                            _drawItems.Add(new DrawItem
                            {
                                sortY = e.y - 0.004f,
                                centerX = e.x,
                                baseY = baseY,
                                width = scale,
                                height = hScale,
                                atlasSlot = e.hasIronWeapon ? EntityArtLayout.IronSwordOverlay : EntityArtLayout.CopperSwordOverlay,
                                flipX = e.facingLeft,
                                tint = baseTint
                            });
                        }

                        // 6) Indicador visual del recurso que transporta hacia la hoguera
                        if (e.carriedAmount > 0 && e.carriedResource != ResourceKind.None)
                        {
                            _drawItems.Add(new DrawItem
                            {
                                sortY = e.y - 0.005f,
                                centerX = e.x + (e.facingLeft ? -0.35f : 0.35f),
                                baseY = e.y + 0.30f + bob,
                                width = 0.55f,
                                height = 0.55f,
                                atlasSlot = EntityArtLayout.CarryDot,
                                flipX = false,
                                tint = GetResourceColor(e.carriedResource)
                            });
                        }
                        break;
                }
            }

            // 3. Efectos visuales breves de poderes de dios (lluvia, rayo, meteorito)
            IReadOnlyList<PowerVisualEffect> fxs = _entityManager.VisualEffects;
            for (int i = 0; i < fxs.Count; i++)
            {
                PowerVisualEffect fx = fxs[i];
                float ratio = Mathf.Clamp01(fx.timeLeft / Mathf.Max(0.01f, fx.duration));
                Color32 c = fx.color;
                c.a = (byte)Mathf.RoundToInt(fx.color.a * ratio);
                float diam = fx.radius * 2f * (1.15f - ratio * 0.25f);
                _drawItems.Add(new DrawItem
                {
                    sortY = -10000f,
                    centerX = fx.x,
                    baseY = fx.y - diam * 0.5f,
                    width = diam,
                    height = diam,
                    atlasSlot = EntityArtLayout.TerritoryTile,
                    flipX = false,
                    tint = c
                });
            }

            // Ordenar de norte (Y mayor) a sur (Y menor)
            _drawItems.Sort((a, b) => b.sortY.CompareTo(a.sortY));

            _vertices.Clear();
            _uvs.Clear();
            _colors.Clear();
            _triangles.Clear();

            float invW = 1f / EntityArtLayout.AtlasWidth;
            float invH = 1f / EntityArtLayout.AtlasHeight;
            int tilePx = EntityArtLayout.TilePixels;

            for (int i = 0; i < _drawItems.Count; i++)
            {
                DrawItem item = _drawItems[i];
                int col = item.atlasSlot % EntityArtLayout.Columns;
                int rowTop = item.atlasSlot / EntityArtLayout.Columns;
                int rowBottom = (EntityArtLayout.Rows - 1) - rowTop;

                float uLeft = (col * tilePx + 0.05f) * invW;
                float uRight = ((col + 1) * tilePx - 0.05f) * invW;
                if (item.flipX)
                {
                    (uLeft, uRight) = (uRight, uLeft);
                }

                float vBottom = (rowBottom * tilePx + 0.05f) * invH;
                float vTop = ((rowBottom + 1) * tilePx - 0.05f) * invH;

                float halfW = item.width * 0.5f;
                int vStart = _vertices.Count;

                _vertices.Add(new Vector3(item.centerX - halfW, item.baseY, 0f));
                _vertices.Add(new Vector3(item.centerX - halfW, item.baseY + item.height, 0f));
                _vertices.Add(new Vector3(item.centerX + halfW, item.baseY + item.height, 0f));
                _vertices.Add(new Vector3(item.centerX + halfW, item.baseY, 0f));

                _uvs.Add(new Vector2(uLeft, vBottom));
                _uvs.Add(new Vector2(uLeft, vTop));
                _uvs.Add(new Vector2(uRight, vTop));
                _uvs.Add(new Vector2(uRight, vBottom));

                _colors.Add(item.tint);
                _colors.Add(item.tint);
                _colors.Add(item.tint);
                _colors.Add(item.tint);

                _triangles.Add(vStart);
                _triangles.Add(vStart + 1);
                _triangles.Add(vStart + 2);
                _triangles.Add(vStart);
                _triangles.Add(vStart + 2);
                _triangles.Add(vStart + 3);
            }

            _mesh.Clear();
            if (_vertices.Count > 0)
            {
                _mesh.SetVertices(_vertices);
                _mesh.SetUVs(0, _uvs);
                _mesh.SetColors(_colors);
                _mesh.SetTriangles(_triangles, 0, calculateBounds: true);
            }
        }

        private void AppendTerritoryOverlay(NewWorld.Core.WorldGrid grid)
        {
            IReadOnlyList<VillageData> villages = _entityManager.Villages;
            int vCount = villages.Count;
            if (vCount == 0) return;

            int w = grid.Width;
            int h = grid.Height;
            int minX = w - 1, maxX = 0, minY = h - 1, maxY = 0;

            for (int i = 0; i < vCount; i++)
            {
                VillageData v = villages[i];
                int r = v.territoryRadius + 2;
                if (v.centerX - r < minX) minX = Mathf.Max(0, v.centerX - r);
                if (v.centerX + r > maxX) maxX = Mathf.Min(w - 1, v.centerX + r);
                if (v.centerY - r < minY) minY = Mathf.Max(0, v.centerY - r);
                if (v.centerY + r > maxY) maxY = Mathf.Min(h - 1, v.centerY + r);
            }

            if (minX > maxX || minY > maxY) return;

            int boxW = maxX - minX + 1;
            int boxH = maxY - minY + 1;
            int needed = boxW * boxH;
            if (_territoryOwnerBuffer == null || _territoryOwnerBuffer.Length < needed)
            {
                _territoryOwnerBuffer = new int[needed];
            }

            // Asignación Voronoi por cercanía dentro del radio territorial de cada aldea
            for (int y = minY; y <= maxY; y++)
            {
                int localRow = (y - minY) * boxW;
                for (int x = minX; x <= maxX; x++)
                {
                    TileType tile = grid.GetTile(x, y);
                    if (tile == TileType.DeepWater || tile == TileType.ShallowWater)
                    {
                        _territoryOwnerBuffer[localRow + (x - minX)] = -1;
                        continue;
                    }

                    int bestIdx = -1;
                    int bestDistSq = int.MaxValue;
                    for (int i = 0; i < vCount; i++)
                    {
                        VillageData v = villages[i];
                        int dx = x - v.centerX;
                        int dy = y - v.centerY;
                        int dSq = dx * dx + dy * dy;
                        int maxR = v.territoryRadius;
                        if (dSq <= maxR * maxR && dSq < bestDistSq)
                        {
                            bestDistSq = dSq;
                            bestIdx = i;
                        }
                    }

                    _territoryOwnerBuffer[localRow + (x - minX)] = bestIdx;
                }
            }

            // Dibujar relleno translúcido y borde brillante del color de cada aldea
            for (int y = minY; y <= maxY; y++)
            {
                int ly = y - minY;
                int localRow = ly * boxW;
                for (int x = minX; x <= maxX; x++)
                {
                    int lx = x - minX;
                    int owner = _territoryOwnerBuffer[localRow + lx];
                    if (owner < 0) continue;

                    bool isBorder =
                        lx == 0 || lx == boxW - 1 || ly == 0 || ly == boxH - 1 ||
                        _territoryOwnerBuffer[localRow + lx - 1] != owner ||
                        _territoryOwnerBuffer[localRow + lx + 1] != owner ||
                        _territoryOwnerBuffer[(ly - 1) * boxW + lx] != owner ||
                        _territoryOwnerBuffer[(ly + 1) * boxW + lx] != owner;

                    Color32 col = villages[owner].bannerColor;
                    col.a = (byte)(isBorder ? 210 : 72);

                    _drawItems.Add(new DrawItem
                    {
                        sortY = 100001f,
                        centerX = x + 0.5f,
                        baseY = y,
                        width = 1.02f,
                        height = 1.02f,
                        atlasSlot = EntityArtLayout.TerritoryTile,
                        flipX = false,
                        tint = col
                    });
                }
            }
        }

        private static int ResolveBuildingSlot(WorldBuilding b, int fireFrame)
        {
            if (!b.isComplete) return EntityArtLayout.ConstructionSite;
            if (b.upgradeTier > 0)
            {
                return b.type switch
                {
                    BuildingType.SmallHut => EntityArtLayout.StoneSmallHut,
                    BuildingType.MediumHut => EntityArtLayout.StoneMediumHut,
                    BuildingType.LargeHut => EntityArtLayout.StoneLargeHut,
                    _ => EntityArtLayout.StoneSmallHut
                };
            }

            return b.type switch
            {
                BuildingType.SmallHut => EntityArtLayout.SmallHut,
                BuildingType.MediumHut => EntityArtLayout.MediumHut,
                BuildingType.LargeHut => EntityArtLayout.LargeHut,
                BuildingType.CowStable => EntityArtLayout.CowStable,
                BuildingType.ChickenCoop => EntityArtLayout.ChickenCoop,
                BuildingType.Forge => fireFrame == EntityArtLayout.CampfireFrame0
                    ? EntityArtLayout.ForgeFrame0
                    : EntityArtLayout.ForgeFrame1,
                BuildingType.Castle => EntityArtLayout.Castle,
                _ => EntityArtLayout.SmallHut
            };
        }

        private static float ResolveBuildingSize(WorldBuilding b)
        {
            if (!b.isComplete) return 2.10f;
            return b.type switch
            {
                BuildingType.SmallHut => 2.15f,
                BuildingType.MediumHut => 2.60f,
                BuildingType.LargeHut => 3.08f,
                BuildingType.CowStable => 2.80f,
                BuildingType.ChickenCoop => 2.45f,
                BuildingType.Forge => 2.85f,
                BuildingType.Castle => 3.45f,
                _ => 2.25f
            };
        }

        private static Color32 VaryColor(Color32 baseCol, int entityId)
        {
            int delta = ((entityId * 37) % 41) - 20; // -20..+20
            byte r = (byte)Mathf.Clamp(baseCol.r + delta, 25, 255);
            byte g = (byte)Mathf.Clamp(baseCol.g + delta, 25, 255);
            byte b = (byte)Mathf.Clamp(baseCol.b + delta, 25, 255);
            return new Color32(r, g, b, 255);
        }

        private static Color32 GetResourceColor(ResourceKind kind)
        {
            return kind switch
            {
                ResourceKind.Wood => new Color32(158, 102, 54, 255),
                ResourceKind.Fruit => new Color32(246, 68, 78, 255),
                ResourceKind.Stone => new Color32(168, 172, 182, 255),
                ResourceKind.Copper => new Color32(244, 146, 72, 255),
                ResourceKind.Iron => new Color32(204, 224, 248, 255),
                _ => White
            };
        }

        private void EnsureLayerAndResources()
        {
#if UNITY_EDITOR
            if (entityAtlas == null)
            {
                entityAtlas = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(EntityArtLayout.AtlasAssetPath);
            }
#endif
            Texture2D activeAtlas = entityAtlas;
            if (activeAtlas == null)
            {
                if (_fallbackAtlas == null)
                {
                    _fallbackAtlas = BuildDefaultAtlasTexture();
                }
                activeAtlas = _fallbackAtlas;
            }

            if (_material == null)
            {
                Shader shader = Shader.Find("Sprites/Default");
                _material = new Material(shader);
            }
            _material.mainTexture = activeAtlas;

            if (_layerObject == null)
            {
                Transform existing = transform.Find("EntitiesLayer");
                if (existing != null)
                {
                    _layerObject = existing.gameObject;
                }
                else
                {
                    _layerObject = new GameObject("EntitiesLayer");
                    _layerObject.transform.SetParent(transform, false);
                }
                _layerObject.transform.localPosition = new Vector3(0f, 0f, -0.08f);
            }

            if (_meshFilter == null)
            {
                _meshFilter = _layerObject.GetComponent<MeshFilter>();
                if (_meshFilter == null) _meshFilter = _layerObject.AddComponent<MeshFilter>();
            }

            if (_meshRenderer == null)
            {
                _meshRenderer = _layerObject.GetComponent<MeshRenderer>();
                if (_meshRenderer == null) _meshRenderer = _layerObject.AddComponent<MeshRenderer>();
                _meshRenderer.sortingOrder = 4;
                _meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
                _meshRenderer.receiveShadows = false;
            }

            _meshRenderer.sharedMaterial = _material;

            if (_mesh == null)
            {
                _mesh = new Mesh
                {
                    name = "WorldEntitiesMesh",
                    indexFormat = IndexFormat.UInt32
                };
                _mesh.MarkDynamic();
                _meshFilter.sharedMesh = _mesh;
            }
        }

        /// <summary>
        /// Genera el atlas pixel-art inicial (usado tanto por EntityPixelArtGenerator para crear
        /// Assets/Art/Entities/entities_atlas.png como de respaldo en tiempo de ejecución).
        /// </summary>
        public static Texture2D BuildDefaultAtlasTexture()
        {
            int w = EntityArtLayout.AtlasWidth;
            int h = EntityArtLayout.AtlasHeight;
            Color32[] pixels = new Color32[w * h];

            Dictionary<char, Color32> pal = new Dictionary<char, Color32>
            {
                { '.', new Color32(0, 0, 0, 0) },
                { 's', new Color32(12, 14, 20, 115) },    // Sombra suelo
                { 'K', new Color32(24, 20, 26, 255) },    // Contorno pixel-art
                { 'W', new Color32(252, 250, 244, 255) }, // Blanco puro / máscara tintable
                { 'G', new Color32(214, 212, 204, 255) }, // Blanco sombra / gris claro
                { 'R', new Color32(232, 62, 54, 255) },   // Cresta / fuego rojo
                { 'O', new Color32(246, 152, 46, 255) },  // Pico / fuego naranja
                { 'Y', new Color32(255, 226, 102, 255) }, // Paja luz / llama amarilla
                { 'P', new Color32(216, 174, 72, 255) },  // Paja dorada media
                { 'p', new Color32(166, 124, 44, 255) },  // Paja sombra
                { 'B', new Color32(126, 82, 46, 255) },   // Rama / madera / mancha vaca
                { 'b', new Color32(82, 52, 30, 255) },    // Madera oscura / mancha vaca oscura
                { 'L', new Color32(162, 166, 178, 255) }, // Lobo pelaje luz
                { 'M', new Color32(114, 118, 130, 255) }, // Lobo pelaje medio
                { 'D', new Color32(72, 76, 88, 255) },    // Lobo / piedra oscura
                { 'S', new Color32(242, 198, 156, 255) }, // Piel humana
                { 'H', new Color32(108, 68, 38, 255) },   // Pelo humano
                { 'k', new Color32(58, 44, 34, 255) },    // Botas / puerta oscura
                { 'C', new Color32(226, 186, 152, 255) }, // Morro vaca rosado
                { 'e', new Color32(255, 212, 62, 255) }   // Ojo lobo
            };

            // 0: Gallina reposo
            BlitAtlasSlot(pixels, EntityArtLayout.ChickenIdle, pal, new[]
            {
                "................",
                "................",
                "................",
                "................",
                "........RR......",
                ".......KWWK.....",
                "......KWKWWO....",
                "....KKWWWWK.....",
                "...KWWWWWGK.....",
                "...KWWWGGWK.....",
                "....KGGGGK......",
                ".....K.KK.......",
                ".....O..O.......",
                "....ssssss......",
                "................",
                "................"
            });

            // 1: Gallina paso
            BlitAtlasSlot(pixels, EntityArtLayout.ChickenWalk, pal, new[]
            {
                "................",
                "................",
                "................",
                "........RR......",
                ".......KWWK.....",
                "......KWKWWO....",
                "....KKWWWWK.....",
                "...KWWWWWGK.....",
                "...KWWWGGWK.....",
                "....KGGGGK......",
                "....K...K.......",
                "...O.....O......",
                "....ssssss......",
                "................",
                "................",
                "................"
            });

            // 2: Vaca reposo
            BlitAtlasSlot(pixels, EntityArtLayout.CowIdle, pal, new[]
            {
                "................",
                "................",
                "................",
                "..........K..K..",
                "..KKKKKKKKWbbWK.",
                ".KWWbbWWWWKWKCK.",
                ".KWWbbWWWWWWCCK.",
                ".KWWWWbbWWWWWCK.",
                ".KGGWWbbGGWWKK..",
                "..KKKKKKKKKK....",
                "..KWK....KWK....",
                "..KbK....KbK....",
                ".ssssssssssss...",
                "................",
                "................",
                "................"
            });

            // 3: Vaca paso
            BlitAtlasSlot(pixels, EntityArtLayout.CowWalk, pal, new[]
            {
                "................",
                "................",
                "..........K..K..",
                "..KKKKKKKKWbbWK.",
                ".KWWbbWWWWKWKCK.",
                ".KWWbbWWWWWWCCK.",
                ".KWWWWbbWWWWWCK.",
                ".KGGWWbbGGWWKK..",
                "..KKKKKKKKKK....",
                ".KWK......KWK...",
                ".KbK......KbK...",
                ".ssssssssssss...",
                "................",
                "................",
                "................",
                "................"
            });

            // 4: Lobo reposo
            BlitAtlasSlot(pixels, EntityArtLayout.WolfIdle, pal, new[]
            {
                "................",
                "................",
                "................",
                ".........K..K...",
                "........KMMMK...",
                ".KK....KMeMMLK..",
                "KMLKKKKMMMMLLMK.",
                ".KMMMMMLLMMMMK..",
                "..KDDDDLLDDKK...",
                "..KMK....KMK....",
                "..KDK....KDK....",
                ".ssssssssssss...",
                "................",
                "................",
                "................",
                "................"
            });

            // 5: Lobo carrera/ataque
            BlitAtlasSlot(pixels, EntityArtLayout.WolfWalk, pal, new[]
            {
                "................",
                "................",
                ".........K..K...",
                "........KMMMK...",
                "KK.....KMeMMLK..",
                "KMLKKKKMMMMLLMK.",
                ".KMMMMMLLMMMMK..",
                "..KDDDDLLDDKK...",
                ".KMK......KMK...",
                ".KDK......KDK...",
                ".ssssssssssss...",
                "................",
                "................",
                "................",
                "................",
                "................"
            });

            // 6: Recurso cargado (blanco tintable)
            BlitAtlasSlot(pixels, EntityArtLayout.CarryDot, pal, new[]
            {
                "................",
                "................",
                "................",
                "................",
                ".....KKKKKK.....",
                "....KWWWWWWK....",
                "....KWWWWGGK....",
                "....KWWGGGGK....",
                ".....KKKKKK.....",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................"
            });

            // 7: Camino de aldea (tierra apisonada y piedrecillas)
            BlitAtlasSlot(pixels, EntityArtLayout.RoadTile, pal, new[]
            {
                "..ppppPPPPpppp..",
                ".pPPPPPPYYPPPPp.",
                "pPPGGPPPPPPPPPPp",
                "pPPGGPPPPpPPPPpp",
                "pPPPPPPPPpPPGGPp",
                "pPPPPYYPPPPPGGPp",
                "ppPPPPPPPPPPPPpp",
                "pPPpPPPPGGPPPPpp",
                "pPPpPPPPGGPPPPPp",
                "pPPPPPPPPPPYYPPp",
                "pPPGGPPPPPPPPPPp",
                "pPPGGPPPPpPPPPpp",
                "pPPPPPPPPpPPPPpp",
                "pPPYYPPPPPPGGPPp",
                ".pPPPPPPPPPGGPp.",
                "..ppppPPPPpppp.."
            });

            // 8: Humano piel reposo (blanco tintable por tono de piel)
            BlitAtlasSlot(pixels, EntityArtLayout.HumanSkinIdle, pal, new[]
            {
                "................",
                "................",
                ".....KKKKKK.....",
                "....KWWWWWWK....",
                "....KWWWWWWK....",
                "....KWKWWKWK....",
                ".....KWWWWK.....",
                "....K......K....",
                "...KW......WK...",
                "...KW......WK...",
                "....K......K....",
                ".....Kk..kK.....",
                ".....Kk..kK.....",
                "....ssssssss....",
                "................",
                "................"
            });

            // 9: Humano piel paso
            BlitAtlasSlot(pixels, EntityArtLayout.HumanSkinWalk, pal, new[]
            {
                "................",
                ".....KKKKKK.....",
                "....KWWWWWWK....",
                "....KWWWWWWK....",
                "....KWKWWKWK....",
                ".....KWWWWK.....",
                "....K......K....",
                "...KW......WK...",
                "....K......K....",
                "....Kk....kK....",
                "....Kk....kK....",
                "....ssssssss....",
                "................",
                "................",
                "................",
                "................"
            });

            // 10-11: Ropa estilo 0 — Túnica clásica
            BlitAtlasSlot(pixels, EntityArtLayout.OutfitTunicIdle, pal, new[]
            {
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                ".....WWWWWW.....",
                ".....WWWWGG.....",
                ".....WWWGGG.....",
                ".....GGGGGG.....",
                "................",
                "................",
                "................",
                "................",
                "................"
            });
            BlitAtlasSlot(pixels, EntityArtLayout.OutfitTunicWalk, pal, new[]
            {
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                ".....WWWWWW.....",
                ".....WWWWGG.....",
                ".....WWWGGG.....",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................"
            });

            // 12-13: Ropa estilo 1 — Vestido / falda larga
            BlitAtlasSlot(pixels, EntityArtLayout.OutfitDressIdle, pal, new[]
            {
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                ".....WWWWWW.....",
                ".....WWWWGG.....",
                "....WWWWWGGG....",
                "....WWWWGGGG....",
                "....GGGGGGGG....",
                "................",
                "................",
                "................",
                "................"
            });
            BlitAtlasSlot(pixels, EntityArtLayout.OutfitDressWalk, pal, new[]
            {
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                ".....WWWWWW.....",
                ".....WWWWGG.....",
                "....WWWWWGGG....",
                "....GGGGGGGG....",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................"
            });

            // 14-15: Ropa estilo 2 — Chaleco con cinturón oscuro
            BlitAtlasSlot(pixels, EntityArtLayout.OutfitVestIdle, pal, new[]
            {
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                ".....WWKKWW.....",
                ".....WWKKGG.....",
                ".....KKKKKK.....",
                ".....GGGGGG.....",
                "................",
                "................",
                "................",
                "................",
                "................"
            });
            BlitAtlasSlot(pixels, EntityArtLayout.OutfitVestWalk, pal, new[]
            {
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                ".....WWKKWW.....",
                ".....WWKKGG.....",
                ".....KKKKKK.....",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................"
            });

            // 16: Hoguera frame 0
            BlitAtlasSlot(pixels, EntityArtLayout.CampfireFrame0, pal, new[]
            {
                "................",
                "................",
                ".......R........",
                "......ROR.......",
                ".....ROYYR......",
                ".....OYYYO......",
                "....ROYYOOR.....",
                "....OOYYOOO.....",
                "...KbBOOBBbK....",
                "..KDDbBBBbDDK...",
                "..KDDDDDDDDDK...",
                "...KKKKKKKKK....",
                "..sssssssssss...",
                "................",
                "................",
                "................"
            });

            // 17: Hoguera frame 1
            BlitAtlasSlot(pixels, EntityArtLayout.CampfireFrame1, pal, new[]
            {
                "................",
                "........R.......",
                ".......ORR......",
                "......ROYR......",
                ".....OOYYOR.....",
                "....ROYYYYO.....",
                "....OYYYOOR.....",
                "....OOYYOOO.....",
                "...KbBOOBBbK....",
                "..KDDbBBBbDDK...",
                "..KDDDDDDDDDK...",
                "...KKKKKKKKK....",
                "..sssssssssss...",
                "................",
                "................",
                "................"
            });

            // 18: Obra en construcción
            BlitAtlasSlot(pixels, EntityArtLayout.ConstructionSite, pal, new[]
            {
                "................",
                "................",
                "................",
                "......K..K......",
                ".....KBBBBK.....",
                "....KB.YY.BK....",
                "...KB.YPPY.BK...",
                "..KB..B..B..BK..",
                "..KB..B..B..BK..",
                "..KB.YPppPY.BK..",
                "..KBBppppppBBK..",
                "..KBBBBBBBBBBK..",
                ".ssssssssssssss.",
                "................",
                "................",
                "................"
            });

            // 19: Cabaña PEQUEÑA de ramas y paja
            BlitAtlasSlot(pixels, EntityArtLayout.SmallHut, pal, new[]
            {
                "................",
                "......KKKK......",
                ".....KBBBBK.....",
                "....KYYYYYYK....",
                "...KYYPPPPYYK...",
                "..KYYPPppPPYYK..",
                "..KppppBBppppK..",
                "...KBBbkkbBBK...",
                "...KBbbkkbbBK...",
                "...KBBbkkbBBK...",
                "...KBBBBBBBBK...",
                "..ssssssssssss..",
                "................",
                "................",
                "................",
                "................"
            });

            // 20: Casa MEDIANA de ramas y paja con ventanita
            BlitAtlasSlot(pixels, EntityArtLayout.MediumHut, pal, new[]
            {
                ".....KKKKKK.....",
                "....KBBBBBBK....",
                "...KYYYYYYYYK...",
                "..KYYPPPPPPYYK..",
                ".KYYPPppppPPYYK.",
                "KYYPPppBBppPPYYK",
                "KppppBBBBBBppppK",
                ".KBBbBBkkBBYBBK.",
                ".KBbbBBkkBBYBBK.",
                ".KBBbBBkkBBbBBK.",
                ".KBBBBBBBBBBBBK.",
                "ssssssssssssssss",
                "................",
                "................",
                "................",
                "................"
            });

            // 21: Casa GRANDE de madera y paja con chimenea y dos ventanas
            BlitAtlasSlot(pixels, EntityArtLayout.LargeHut, pal, new[]
            {
                "...KK.KKKKKK....",
                "..KDDKBBBBBBKK..",
                ".KDDKYYYYYYYYYK.",
                ".KDDYYPPPPPPYYYK",
                "KYYYYPPppppPPYYK",
                "KYYPPppBBBBppYYK",
                "KppppBBBBBBBBppK",
                "KBYBBbBBkkBBYBBK",
                "KBYBbbBBkkBBYBBK",
                "KBBBbBBBkkBBbBBK",
                "KBBBBBBBBBBBBBBK",
                "ssssssssssssssss",
                "................",
                "................",
                "................",
                "................"
            });

            // 22: Banderín de color de aldea sobre la casa/castillo
            BlitAtlasSlot(pixels, EntityArtLayout.BannerFlagMask, pal, new[]
            {
                "........WWW.....",
                "........WWG.....",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................"
            });

            // 23: Casilla sólida blanca tintable para la superposición de Territorios
            BlitAtlasSlot(pixels, EntityArtLayout.TerritoryTile, pal, new[]
            {
                "WWWWWWWWWWWWWWWW",
                "WWWWWWWWWWWWWWWW",
                "WWWWWWWWWWWWWWWW",
                "WWWWWWWWWWWWWWWW",
                "WWWWWWWWWWWWWWWW",
                "WWWWWWWWWWWWWWWW",
                "WWWWWWWWWWWWWWWW",
                "WWWWWWWWWWWWWWWW",
                "WWWWWWWWWWWWWWWW",
                "WWWWWWWWWWWWWWWW",
                "WWWWWWWWWWWWWWWW",
                "WWWWWWWWWWWWWWWW",
                "WWWWWWWWWWWWWWWW",
                "WWWWWWWWWWWWWWWW",
                "WWWWWWWWWWWWWWWW",
                "WWWWWWWWWWWWWWWW"
            });

            // 24: Establo de VACAS (cobertizo de paja + corral vallado + heno)
            BlitAtlasSlot(pixels, EntityArtLayout.CowStable, pal, new[]
            {
                "................",
                "..KKKKKKKKKKKK..",
                ".KYYYYYYYYYYYYK.",
                "KYYPPPPPPPPPPYYK",
                "KppppBBBBBBppppK",
                ".KBkkkkkkkkkkBK.",
                ".KBkYYPkkPYYkBK.",
                ".KBkPppkkppPkBK.",
                "KBBBB..KK..BBBBK",
                "K.B..B....B..B.K",
                "KBBBBBBBBBBBBBBK",
                "ssssssssssssssss",
                "................",
                "................",
                "................",
                "................"
            });

            // 25: Establo de GALLINAS / Gallinero (caseta de paja + corralito)
            BlitAtlasSlot(pixels, EntityArtLayout.ChickenCoop, pal, new[]
            {
                "................",
                "................",
                "....KKKKKKKK....",
                "...KYYYYYYYYK...",
                "..KYYPPPPPPYYK..",
                "..KppppBBppppK..",
                "...KBBkkkkBBK...",
                "...KBbkYYkbBK...",
                "..KBBBppppBBBK..",
                "..K.B.B..B.B.K..",
                "..KBBBBBBBBBBK..",
                ".ssssssssssssss.",
                "................",
                "................",
                "................",
                "................"
            });

            // 26-27: FORJA de piedra (2 frames con fuego vivo en el horno + yunque)
            BlitAtlasSlot(pixels, EntityArtLayout.ForgeFrame0, pal, new[]
            {
                "..........KK....",
                ".........KGGK...",
                "..KKKKKKKKDDKK..",
                ".KLLLLLLLLDDLLK.",
                "KLLMMMMMMMMDDLLK",
                "KDDDDDDDDDDDDDDK",
                ".KMMMLMkkMLMMMK.",
                ".KMMDMROYRMDMMK.",
                ".KMMDDYYOODDMMK.",
                ".KMMkROYYORkMMK.",
                ".KDDDkkkkkkDDDK.",
                "KDDDD.KKKK.DDDDK",
                "ssssssssssssssss",
                "................",
                "................",
                "................"
            });
            BlitAtlasSlot(pixels, EntityArtLayout.ForgeFrame1, pal, new[]
            {
                ".........KGGK...",
                ".........KDDK...",
                "..KKKKKKKKDDKK..",
                ".KLLLLLLLLDDLLK.",
                "KLLMMMMMMMMDDLLK",
                "KDDDDDDDDDDDDDDK",
                ".KMMMLMkkMLMMMK.",
                ".KMMDMOYROMDMMK.",
                ".KMMDDROYYDDMMK.",
                ".KMMkOYYYYOkMMK.",
                ".KDDDkkkkkkDDDK.",
                "KDDDD.KKKK.DDDDK",
                "ssssssssssssssss",
                "................",
                "................",
                "................"
            });

            // 28: CASTILLO de piedra con torres almenadas y portón
            BlitAtlasSlot(pixels, EntityArtLayout.Castle, pal, new[]
            {
                "................",
                ".K.K..K..K..K.K.",
                ".KLK.KLKKLK.KLK.",
                ".KMK.KMMMMK.KMK.",
                ".KMK.KMLMMK.KMK.",
                ".KMK.KMMMMK.KMK.",
                ".KMMKKMMMMKKMMK.",
                ".KMLMMMMMMMMMMK.",
                ".KMMkMMMMMMkMMK.",
                ".KMMMMkkkkMMMMK.",
                ".KMMMDkBBkDMMMK.",
                ".KDDDDkBBkDDDDK.",
                "ssssssssssssssss",
                "................",
                "................",
                "................"
            });

            // 32-35: 4 Peinados tintables (corto, melena larga, rizado, banda/recogido)
            BlitAtlasSlot(pixels, EntityArtLayout.HairShort, pal, new[]
            {
                "................",
                "................",
                ".....WWWWWW.....",
                "....WWWWWWGG....",
                "....W......G....",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................"
            });
            BlitAtlasSlot(pixels, EntityArtLayout.HairLong, pal, new[]
            {
                "................",
                ".....WWWWWW.....",
                "....WWWWWWGG....",
                "...WW......GG...",
                "...WW......GG...",
                "...WW......GG...",
                "...WG......GG...",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................"
            });
            BlitAtlasSlot(pixels, EntityArtLayout.HairCurly, pal, new[]
            {
                "................",
                "....WWWWWWWW....",
                "...WWWWWWWWGG...",
                "...WW.WW.W.GG...",
                "...W........G...",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................"
            });
            BlitAtlasSlot(pixels, EntityArtLayout.HairBand, pal, new[]
            {
                "................",
                "......WWWW......",
                ".....WWWWGG.....",
                "....RRRRRRRR....",
                "....W......G....",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................"
            });

            // 36: Armadura de cobre (peto + hombreras cobrizas)
            BlitAtlasSlot(pixels, EntityArtLayout.CopperArmorOverlay, pal, new[]
            {
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "....KOYYYYOK....",
                "....KOOOOOOK....",
                ".....KOOOBK.....",
                ".....KBBBBK.....",
                "................",
                "................",
                "................",
                "................",
                "................"
            });

            // 37: Espada de cobre en la mano
            BlitAtlasSlot(pixels, EntityArtLayout.CopperSwordOverlay, pal, new[]
            {
                "................",
                "................",
                "................",
                ".............K..",
                "............KYK.",
                "...........KYOK.",
                "..........KYOK..",
                "..........KOBK..",
                ".........KKBKK..",
                "..........KBK...",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................"
            });

            // 38: Armadura de HIERRO (yelmo + coraza de acero brillante)
            BlitAtlasSlot(pixels, EntityArtLayout.IronArmorOverlay, pal, new[]
            {
                "................",
                "................",
                ".....KKKKKK.....",
                "....KWWWWGGK....",
                "....KGG..GGK....",
                "................",
                "................",
                "....KWWWWGGK....",
                "....KWWGGGGK....",
                ".....KGGDDK.....",
                ".....KDDDDK.....",
                "................",
                "................",
                "................",
                "................",
                "................"
            });

            // 39: Espada de HIERRO brillante
            BlitAtlasSlot(pixels, EntityArtLayout.IronSwordOverlay, pal, new[]
            {
                "................",
                "................",
                "..............K.",
                ".............KWK",
                "............KWGK",
                "...........KWGK.",
                "..........KWGK..",
                "..........KGDK..",
                ".........KKBKK..",
                "..........KBK...",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................"
            });

            // 40: Casa PEQUEÑA mejorada (muros de PIEDRA + tejado de MADERA)
            BlitAtlasSlot(pixels, EntityArtLayout.StoneSmallHut, pal, new[]
            {
                "................",
                "......KKKK......",
                ".....KBBBBK.....",
                "....KBBbbBBK....",
                "...KBBbbbbBBK...",
                "..KbbbbbbbbbbK..",
                "..KLLLLLLLLLLK..",
                "...KLMkBBkMLK...",
                "...KMMkBBkMMK...",
                "...KMDkBBkDMK...",
                "...KDDDDDDDDK...",
                "..ssssssssssss..",
                "................",
                "................",
                "................",
                "................"
            });

            // 41: Casa MEDIANA mejorada (muros de PIEDRA + tejado de MADERA + ventana)
            BlitAtlasSlot(pixels, EntityArtLayout.StoneMediumHut, pal, new[]
            {
                ".....KKKKKK.....",
                "....KBBBBBBK....",
                "...KBBbbbbBBK...",
                "..KBBbbbbbbBBK..",
                ".KBBbbbbbbbbBBK.",
                "KbbbbbbbbbbbbbbK",
                "KLLLLLLLLLLLLLLK",
                ".KLMMLkBBkLYMLK.",
                ".KMMMMkBBkLYMMK.",
                ".KMMDDkBBkDDMMK.",
                ".KDDDDDDDDDDDDK.",
                "ssssssssssssssss",
                "................",
                "................",
                "................",
                "................"
            });

            // 42: Casa GRANDE mejorada (muros de PIEDRA + tejado de MADERA + chimenea y ventanas)
            BlitAtlasSlot(pixels, EntityArtLayout.StoneLargeHut, pal, new[]
            {
                "...KK.KKKKKK....",
                "..KDDKBBBBBBKK..",
                ".KDDKBBbbbbBBBK.",
                ".KDDKBBbbbbbbBBK",
                "KBBbbbbbbbbbbbbK",
                "KbbbbbbbbbbbbbbK",
                "KLLLLLLLLLLLLLLK",
                "KLYMMLkBBkLMYLKK",
                "KLYMMMkBBkMMYLKK",
                "KLMMDDkBBkDDMMKK",
                "KDDDDDDDDDDDDDDK",
                "ssssssssssssssss",
                "................",
                "................",
                "................",
                "................"
            });

            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "EntitiesPixelAtlas"
            };
            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
        }

        private static void BlitAtlasSlot(
            Color32[] atlasPixels,
            int slotIndex,
            Dictionary<char, Color32> palette,
            string[] rowsTopToBottom)
        {
            int tilePx = EntityArtLayout.TilePixels;
            int col = slotIndex % EntityArtLayout.Columns;
            int rowTop = slotIndex / EntityArtLayout.Columns;
            int rowBottom = (EntityArtLayout.Rows - 1) - rowTop;
            int xOffset = col * tilePx;
            int yOffset = rowBottom * tilePx;

            for (int r = 0; r < tilePx; r++)
            {
                string line = r < rowsTopToBottom.Length ? rowsTopToBottom[r] : "";
                int dstY = yOffset + (tilePx - 1 - r);
                int dstRowOffset = dstY * EntityArtLayout.AtlasWidth + xOffset;

                for (int x = 0; x < tilePx; x++)
                {
                    char key = x < line.Length ? line[x] : '.';
                    if (!palette.TryGetValue(key, out Color32 c))
                    {
                        c = new Color32(0, 0, 0, 0);
                    }
                    atlasPixels[dstRowOffset + x] = c;
                }
            }
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
            if (_material != null) Destroy(_material);
            if (_fallbackAtlas != null) Destroy(_fallbackAtlas);
        }
    }
}
