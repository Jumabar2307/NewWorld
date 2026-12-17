using NewWorld.Core;
using NewWorld.Data;
using UnityEngine;

namespace NewWorld.Rendering
{
    /// <summary>
    /// Renderizador pixel-perfect del mundo sobre un SpriteRenderer usando Texture2D.
    /// Solo sube píxeles a GPU cuando la cuadrícula marca IsDirty.
    /// Además del color plano por celda, sube una textura de datos (índice de patrón + modo
    /// de animación) que el shader NewWorld/WorldTerrain usa para mostrar texturas pixel art
    /// animadas al acercar la cámara (agua que fluye, hierba y árboles con ráfagas de viento).
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class WorldRenderer : MonoBehaviour
    {
        public const string TerrainShaderName = "NewWorld/WorldTerrain";
        private const string DefaultMaterialPath = "Assets/Art/Terrain/WorldTerrain.mat";
        private const string DefaultAtlasPath = "Assets/Art/Terrain/terrain_detail_atlas.png";

        private static readonly int CellDataId = Shader.PropertyToID("_CellData");
        private static readonly int DetailAtlasId = Shader.PropertyToID("_DetailAtlas");
        private static readonly int GridSizeId = Shader.PropertyToID("_GridSize");
        private static readonly int AtlasTilesId = Shader.PropertyToID("_AtlasTiles");
        private static readonly int TileTexelsId = Shader.PropertyToID("_TileTexels");
        private static readonly int TexelsPerCellId = Shader.PropertyToID("_TexelsPerCell");

        [SerializeField] private TilePalette palette;
        [SerializeField] private float pixelsPerUnit = 1f;

        [Header("Texturas de detalle al hacer zoom")]
        [SerializeField] private Material terrainMaterial;
        [SerializeField] private Texture2D detailAtlas;

        private SpriteRenderer _spriteRenderer;
        private EcosystemRenderer _ecosystemRenderer;
        private EntityRenderer _entityRenderer;
        private Texture2D _texture;
        private Texture2D _dataTexture;
        private Sprite _sprite;
        private Color32[] _pixelBuffer;
        private Color32[] _dataBuffer;
        private Material _materialInstance;
        private WorldGrid _grid;

        public TilePalette Palette
        {
            get => palette;
            set
            {
                palette = value;
                _grid?.MarkDirty();
            }
        }

        public void Initialize(WorldGrid grid, TilePalette tilePalette)
        {
            _grid = grid;
            if (tilePalette != null)
            {
                palette = tilePalette;
            }

            if (_spriteRenderer == null)
            {
                _spriteRenderer = GetComponent<SpriteRenderer>();
            }

            if (_ecosystemRenderer == null)
            {
                _ecosystemRenderer = GetComponent<EcosystemRenderer>();
                if (_ecosystemRenderer == null)
                {
                    _ecosystemRenderer = gameObject.AddComponent<EcosystemRenderer>();
                }
            }

            RebuildTexture();
            ApplyTerrainMaterial();
            RefreshIfDirty(force: true);
            _ecosystemRenderer.Initialize(_grid);
        }

        public void BindEntityManager(NewWorld.Simulation.WorldEntityManager entityManager)
        {
            if (_entityRenderer == null)
            {
                _entityRenderer = GetComponent<EntityRenderer>();
                if (_entityRenderer == null)
                {
                    _entityRenderer = gameObject.AddComponent<EntityRenderer>();
                }
            }

            _entityRenderer.Initialize(entityManager);
        }

        public bool ShowTerritories
        {
            get => _entityRenderer != null && _entityRenderer.ShowTerritories;
            set
            {
                if (_entityRenderer != null)
                {
                    _entityRenderer.ShowTerritories = value;
                }
            }
        }

        private void LateUpdate()
        {
            RefreshIfDirty(force: false);
        }

        public void RefreshIfDirty(bool force = false)
        {
            if (_grid == null || palette == null || _texture == null)
            {
                return;
            }

            if (!force && !_grid.IsDirty)
            {
                return;
            }

            int length = _grid.Length;
            for (int i = 0; i < length; i++)
            {
                TileType tile = _grid.GetTile(i);
                BiomeType biome = _grid.GetBiome(i);
                _pixelBuffer[i] = palette.ResolveCellColor(tile, biome);

                int tileIndex = TerrainDetailLayout.GetTileIndex(tile, biome);
                _dataBuffer[i] = new Color32(
                    (byte)tileIndex,
                    (byte)TerrainDetailLayout.GetAnimMode(tileIndex),
                    0,
                    255);
            }

            _texture.SetPixels32(_pixelBuffer);
            _texture.Apply(updateMipmaps: false, makeNoLongerReadable: false);

            _dataTexture.SetPixels32(_dataBuffer);
            _dataTexture.Apply(updateMipmaps: false, makeNoLongerReadable: false);

            _grid.ClearDirty();
        }

        public bool TryWorldToTile(Vector3 worldPosition, out int x, out int y)
        {
            Vector3 local = transform.InverseTransformPoint(worldPosition);
            x = Mathf.FloorToInt(local.x * pixelsPerUnit);
            y = Mathf.FloorToInt(local.y * pixelsPerUnit);
            return _grid != null && _grid.InBounds(x, y);
        }

        public Vector3 TileToWorldCenter(int x, int y)
        {
            float invPpu = 1f / pixelsPerUnit;
            Vector3 local = new Vector3((x + 0.5f) * invPpu, (y + 0.5f) * invPpu, 0f);
            return transform.TransformPoint(local);
        }

        private void RebuildTexture()
        {
            if (_grid == null)
            {
                return;
            }

            if (_texture != null) Destroy(_texture);
            if (_dataTexture != null) Destroy(_dataTexture);
            if (_sprite != null) Destroy(_sprite);

            _texture = new Texture2D(_grid.Width, _grid.Height, TextureFormat.RGBA32, mipChain: false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "WorldGridTexture"
            };

            // Datos crudos (no son colores): textura lineal para que el shader lea los bytes exactos.
            _dataTexture = new Texture2D(_grid.Width, _grid.Height, TextureFormat.RGBA32, mipChain: false, linear: true)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "WorldGridDataTexture"
            };

            _pixelBuffer = new Color32[_grid.Length];
            _dataBuffer = new Color32[_grid.Length];
            _sprite = Sprite.Create(
                _texture,
                new Rect(0f, 0f, _grid.Width, _grid.Height),
                Vector2.zero,
                pixelsPerUnit
            );
            _sprite.name = "WorldGridSprite";
            _spriteRenderer.sprite = _sprite;
        }

        private void ApplyTerrainMaterial()
        {
            if (_spriteRenderer == null || _grid == null)
            {
                return;
            }

#if UNITY_EDITOR
            if (terrainMaterial == null)
            {
                terrainMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(DefaultMaterialPath);
            }
            if (detailAtlas == null)
            {
                detailAtlas = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(DefaultAtlasPath);
            }
#endif

            if (_materialInstance == null)
            {
                Shader shader = terrainMaterial != null ? terrainMaterial.shader : Shader.Find(TerrainShaderName);
                if (shader == null || !shader.isSupported)
                {
                    // Sin shader de detalle: se mantiene el color plano clásico de Donovis.
                    return;
                }

                _materialInstance = terrainMaterial != null ? new Material(terrainMaterial) : new Material(shader);
                _materialInstance.name = "WorldTerrain (Instance)";
            }

            if (detailAtlas != null)
            {
                _materialInstance.SetTexture(DetailAtlasId, detailAtlas);
            }

            _materialInstance.SetTexture(CellDataId, _dataTexture);
            _materialInstance.SetVector(GridSizeId, new Vector4(_grid.Width, _grid.Height, 0f, 0f));
            _materialInstance.SetFloat(AtlasTilesId, TerrainDetailLayout.AtlasColumns);
            _materialInstance.SetFloat(TileTexelsId, TerrainDetailLayout.TileTexels);
            _materialInstance.SetFloat(TexelsPerCellId, TerrainDetailLayout.TexelsPerCell);
            _spriteRenderer.sharedMaterial = _materialInstance;
        }

        private void OnDestroy()
        {
            if (_sprite != null) Destroy(_sprite);
            if (_texture != null) Destroy(_texture);
            if (_dataTexture != null) Destroy(_dataTexture);
            if (_materialInstance != null) Destroy(_materialInstance);
        }
    }
}
