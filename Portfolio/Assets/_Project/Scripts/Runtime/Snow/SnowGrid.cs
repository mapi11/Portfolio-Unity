using UnityEngine;
using UnityEngine.Rendering;

namespace Portfolio.Snow
{
    // Preview the same procedural mesh in the editor and in the player.
    [ExecuteAlways, RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class SnowGrid : MonoBehaviour
    {
        Mesh grid;
        MaterialPropertyBlock properties;
        Vector4 shape;
        float softness;
        Vector2Int cells;

        void OnEnable() => Refresh();

#if UNITY_EDITOR
        void Update()
        {
            if (!Application.IsPlaying(gameObject)) Refresh();
        }
#endif

        void Refresh()
        {
            if (TryGetComponent(out InteractiveSnow snow)) Apply(snow);
        }

        public void Apply(InteractiveSnow snow)
        {
            var next = new Vector4(snow.width, snow.length, snow.snowThickness, snow.Radius);
            var resolution = snow.Cells;
            if (grid && next.Equals(shape) && softness == snow.Softness && cells == resolution) return;

            if (!grid || cells != resolution || shape.x != next.x || shape.y != next.y)
            {
                Release();
                grid = Generate(snow.width, snow.length, resolution.x, resolution.y);
                GetComponent<MeshFilter>().sharedMesh = grid;
            }
            cells = resolution;
            softness = snow.Softness;
            shape = next;
            float height = snow.snowThickness + .26f;
            grid.bounds = new Bounds(Vector3.up*(height*.5f-.02f),
                new Vector3(snow.width,height,snow.length));
            properties ??= new MaterialPropertyBlock();
            properties.SetVector("_SnowArea",shape);
            properties.SetFloat("_EdgeSoftness",softness);
            GetComponent<MeshRenderer>().SetPropertyBlock(properties);
        }

        static Mesh Generate(float width, float length, int nx, int nz)
        {
            var vertices = new Vector3[(nx+1)*(nz+1)];
            var uv = new Vector2[vertices.Length];
            var indices = new int[nx*nz*6];
            int t = 0;
            for (int z = 0; z <= nz; z++)
            for (int x = 0; x <= nx; x++)
            {
                int i = z*(nx+1)+x;
                uv[i] = new Vector2((float)x/nx, (float)z/nz);
                vertices[i] = new Vector3((uv[i].x-.5f)*width,0,(uv[i].y-.5f)*length);
                if (x == nx || z == nz) continue;
                indices[t++] = i;
                indices[t++] = i+nx+1;
                indices[t++] = i+1;
                indices[t++] = i+1;
                indices[t++] = i+nx+1;
                indices[t++] = i+nx+2;
            }
            var mesh = new Mesh
            {
                name = "Snow grid", hideFlags = HideFlags.HideAndDontSave,
                indexFormat = IndexFormat.UInt32, vertices = vertices, uv = uv, triangles = indices
            };
            mesh.UploadMeshData(true);
            return mesh;
        }

        void OnDisable()
        {
            GetComponent<MeshRenderer>().SetPropertyBlock(null);
            Release();
        }

        void Release()
        {
            if (!grid) return;
            GetComponent<MeshFilter>().sharedMesh = null;
            if (Application.IsPlaying(gameObject)) Destroy(grid);
            else DestroyImmediate(grid);
        }
    }
}
