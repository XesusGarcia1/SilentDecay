using System.Collections.Generic;
using UnityEngine;

namespace SilentDecay.Forest
{
    /// <summary>
    /// Constructor de entorno 3D de alta calidad para el Capítulo 4 (Bosque Liminal):
    /// - Terreno 3D esculpido (112x112) con colinas naturales, camino de tierra/barro ondulado y Normal Map PBR.
    /// - Más de 650 matas de pasto y helechos 3D con recorte alpha combinadas en 1 solo Mesh (1 Draw Call, 60 FPS en móvil).
    /// - Refugio/puesto del Guardabosques con mesa de madera y farol cálido parpadeante en el claro inicial.
    /// - Cercas rústicas de madera (algunas rotas/inclinadas) bordeando el camino forestal.
    /// - Portón de madera del puesto forestal para la salida final.
    /// - Niebla baja en movimiento y motas suaves con textura Gaussiana circular (sin cuadros blancos).
    /// </summary>
    public static class ForestEnvironmentBuilder
    {
        public const float TerrainSize = 152f;
        public const float TerrainCenterZ = 20f;
        public static readonly Vector3 JunctionOrigin = new Vector3(0f, 0f, 16f);
        public static readonly float[] BranchAngles = new float[] { -42f, 0f, 42f };

        /// <summary>
        /// Smoothstep estilo GLSL: devuelve [0..1] interpolando suavemente cuando x va de edge0 a edge1.
        /// (Nota: Mathf.SmoothStep en Unity devuelve [from..to] para t en [0..1], por eso usamos este helper).
        /// </summary>
        private static float SmoothRange(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(0.0001f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        /// <summary>
        /// Máscara orgánica del camino de tierra/barro (1.0 = centro del camino, 0.0 = bosque/colina).
        /// Camino largo con curvatura natural (~37m de entrada + 3 senderos de ~42m).
        /// </summary>
        public static float SampleTrailMask(float x, float z)
        {
            float mask = 0f;

            // 1. Camino principal de entrada (z = -28 a +16) con curva en S para ocultar el cruce en la niebla
            float mainEndFade = SmoothRange(-29f, -23f, z) * (1f - SmoothRange(13.5f, 19.5f, z));
            if (mainEndFade > 0.001f)
            {
                float curveX = Mathf.Sin((z + 8f) * 0.085f) * 2.1f;
                float dist = Mathf.Abs(x - curveX);
                float roadHalfWidth = Mathf.Lerp(2.5f, 4.0f, SmoothRange(6f, 16f, z));
                float edgeNoise = (Mathf.PerlinNoise(x * 0.30f + 11f, z * 0.30f + 3f) - 0.5f) * 0.75f;
                float m = (1f - SmoothRange(roadHalfWidth * 0.6f, roadHalfWidth + 2.4f + edgeNoise, dist)) * mainEndFade;
                if (m > mask) mask = m;
            }

            // 2. Claro amplio del cruce alrededor de (0, 16)
            float dJunc = Vector2.Distance(new Vector2(x, z), new Vector2(JunctionOrigin.x, JunctionOrigin.z));
            float juncNoise = (Mathf.PerlinNoise(x * 0.22f + 2f, z * 0.22f + 9f) - 0.5f) * 1.2f;
            float juncMask = 1f - SmoothRange(3.8f, 8.4f + juncNoise, dJunc);
            if (juncMask > mask) mask = juncMask;

            // 3. Claro frente al refugio del guardabosques (-5.2, -14.5)
            float dPost = Vector2.Distance(new Vector2(x, z), new Vector2(-5.2f, -14.5f));
            float postMask = 1f - SmoothRange(2.8f, 6.2f, dPost);
            if (postMask > mask) mask = postMask;

            // 4. Los 3 senderos divergentes (-42°, 0°, +42°) extendidos a ~44m en la niebla
            Vector3 fromJ = new Vector3(x - JunctionOrigin.x, 0f, z - JunctionOrigin.z);
            for (int i = 0; i < BranchAngles.Length; i++)
            {
                Vector3 local = Quaternion.Euler(0f, -BranchAngles[i], 0f) * fromJ;
                float lenFade = SmoothRange(-4.0f, 0.5f, local.z) * (1f - SmoothRange(41f, 49f, local.z));
                if (lenFade > 0.001f)
                {
                    float wobble = Mathf.Sin(local.z * 0.10f + i * 2.1f) * 1.15f;
                    float dist = Mathf.Abs(local.x - wobble);
                    float eNoise = (Mathf.PerlinNoise(local.x * 0.28f + i * 7f, local.z * 0.28f + 4f) - 0.5f) * 0.7f;
                    float bm = (1f - SmoothRange(1.75f, 4.3f + eNoise, dist)) * lenFade;
                    if (bm > mask) mask = bm;
                }
            }

            return Mathf.Clamp01(mask);
        }

        /// <summary>
        /// Altura exacta Y del terreno 3D esculpido en cualquier coordenada (x, z).
        /// Colinas suaves dentro del área jugable y laderas arboladas altas rodeando el valle exterior.
        /// </summary>
        public static float SampleTerrainHeight(float x, float z)
        {
            float trail = SampleTrailMask(x, z);

            // Relieve natural suave de colinas fuera de los senderos (sin barrancos ni cortes)
            float macroHill = Mathf.PerlinNoise(x * 0.028f + 13.7f, z * 0.028f + 29.1f) * 1.65f;
            float midBump   = Mathf.PerlinNoise(x * 0.070f + 41.2f, z * 0.070f + 7.8f)  * 0.45f;
            float microSoil = (Mathf.PerlinNoise(x * 0.26f  + 3.1f,  z * 0.26f  + 19.4f) - 0.5f) * 0.08f;

            // Elevación natural de colinas/laderas arboladas fuera del perímetro jugable (elimina el horizonte plano)
            float radial = Vector2.Distance(new Vector2(x, z), new Vector2(0f, 16f));
            float rimMask = SmoothRange(42f, 72f, radial);
            float ridgeNoise = Mathf.PerlinNoise(x * 0.06f + 5.3f, z * 0.06f + 19.7f) * 3.8f;
            float valleyRim = rimMask * (8.0f + ridgeNoise);

            float offTrailHeight = macroHill * 0.65f + midBump + microSoil + valleyRim;

            // En el camino: suavemente ondulado y siempre caminable sin escalones
            float trailBase = Mathf.Sin(z * 0.045f) * 0.14f + microSoil * 0.3f;
            float rutDip = (trail > 0.55f) ? -0.05f * Mathf.Sin(Mathf.Clamp01((trail - 0.55f) / 0.45f) * Mathf.PI) : 0f;

            return Mathf.Lerp(offTrailHeight, trailBase + rutDip, SmoothRange(0f, 1f, trail));
        }

        public static Vector3 SampleTerrainNormal(float x, float z)
        {
            float eps = 0.45f;
            float hL = SampleTerrainHeight(x - eps, z);
            float hR = SampleTerrainHeight(x + eps, z);
            float hD = SampleTerrainHeight(x, z - eps);
            float hU = SampleTerrainHeight(x, z + eps);
            return new Vector3(hL - hR, 2f * eps, hD - hU).normalized;
        }

        // ─── 1. TERRENO 3D ESCULPIDO + TEXTURA PBR + NORMAL MAP ───────────────

        public static Mesh GenerateTerrainMesh()
        {
            int res = 140;
            float half = TerrainSize * 0.5f;
            float minX = -half;
            float minZ = TerrainCenterZ - half;

            Vector3[] verts = new Vector3[(res + 1) * (res + 1)];
            Vector2[] uvs   = new Vector2[verts.Length];
            int[] tris      = new int[res * res * 6];

            for (int iz = 0; iz <= res; iz++)
            {
                float tz = iz / (float)res;
                float wz = minZ + tz * TerrainSize;
                for (int ix = 0; ix <= res; ix++)
                {
                    float tx = ix / (float)res;
                    float wx = minX + tx * TerrainSize;
                    int idx = iz * (res + 1) + ix;
                    verts[idx] = new Vector3(wx, SampleTerrainHeight(wx, wz), wz);
                    uvs[idx] = new Vector2(tx, tz);
                }
            }

            int ti = 0;
            for (int iz = 0; iz < res; iz++)
            {
                for (int ix = 0; ix < res; ix++)
                {
                    int v00 = iz * (res + 1) + ix;
                    int v10 = v00 + 1;
                    int v01 = v00 + (res + 1);
                    int v11 = v01 + 1;

                    tris[ti++] = v00; tris[ti++] = v01; tris[ti++] = v10;
                    tris[ti++] = v10; tris[ti++] = v01; tris[ti++] = v11;
                }
            }

            Mesh mesh = new Mesh();
            mesh.name = "ForestSculptedTerrainMesh";
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static GameObject BuildSculptedTerrain(Transform parent, Mesh existingMesh = null, Material existingMat = null)
        {
            float half = TerrainSize * 0.5f;
            float minX = -half;
            float minZ = TerrainCenterZ - half;

            Mesh mesh = existingMesh != null ? existingMesh : GenerateTerrainMesh();

            GameObject terrainObj = new GameObject("Forest_SculptedTerrain");
            terrainObj.transform.SetParent(parent, false);
            terrainObj.layer = 0; // Default layer (GroundLayers del CharacterController)

            MeshFilter mf = terrainObj.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;

            MeshRenderer mr = terrainObj.AddComponent<MeshRenderer>();
            mr.sharedMaterial = existingMat != null ? existingMat : CreateTerrainPBRMaterial(minX, minZ);

            MeshCollider mc = terrainObj.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;

            // Losa física de respaldo bajo el terreno para hacer físicamente imposible caer al vacío
            GameObject safetyFloor = new GameObject("Forest_SafetySubFloor");
            safetyFloor.transform.SetParent(terrainObj.transform, false);
            safetyFloor.layer = 0;
            safetyFloor.transform.localPosition = new Vector3(0f, -1.6f, TerrainCenterZ);
            BoxCollider safetyCol = safetyFloor.AddComponent<BoxCollider>();
            safetyCol.size = new Vector3(TerrainSize + 20f, 2.0f, TerrainSize + 20f);

            return terrainObj;
        }

        public static void GenerateTerrainTextures(out Texture2D albedo, out Texture2D normalMap)
        {
            float half = TerrainSize * 0.5f;
            GenerateTerrainTexturesInternal(-half, TerrainCenterZ - half, out albedo, out normalMap);
        }

        public static void GenerateSoilDetailTextures(out Texture2D detailAlbedo, out Texture2D detailNormal)
        {
            int size = 256;
            detailAlbedo = new Texture2D(size, size, TextureFormat.RGBA32, true);
            detailAlbedo.wrapMode = TextureWrapMode.Repeat;
            detailAlbedo.filterMode = FilterMode.Bilinear;

            float[] h = new float[size * size];
            Color[] pix = new Color[size * size];

            // Textura tileable (sin costuras) de barro húmedo, gravilla fina y agujas de pino para micro-detalle a los pies
            for (int y = 0; y < size; y++)
            {
                float ty = y / (float)size;
                for (int x = 0; x < size; x++)
                {
                    float tx = x / (float)size;
                    // Ruido periódico sin costuras usando ángulos en toroide (cos/sin)
                    float ax = tx * Mathf.PI * 2f;
                    float ay = ty * Mathf.PI * 2f;
                    float n1 = Mathf.PerlinNoise(Mathf.Cos(ax) * 2.2f + 10f, Mathf.Sin(ax) * 2.2f + Mathf.Cos(ay) * 2.2f + 10f);
                    float n2 = Mathf.PerlinNoise(Mathf.Sin(ax * 2f) * 3.5f + 27f, Mathf.Cos(ay * 2f) * 3.5f + 14f);
                    float grit = Mathf.PerlinNoise(Mathf.Cos(ax * 4f) * 5.0f + 51f, Mathf.Sin(ay * 4f) * 5.0f + 33f);
                    float twigs = Mathf.PerlinNoise(Mathf.Cos(ax * 3f + ay * 2f) * 4.2f + 71f, Mathf.Sin(ay * 5f) * 4.2f + 19f);

                    float val = n1 * 0.42f + n2 * 0.30f + grit * 0.18f + twigs * 0.10f;
                    // En URP _DETAIL_MULX2: 0.5 = neutro, <0.5 oscurece grietas, >0.5 resalta piedritas y agujas húmedas
                    float detailGray = Mathf.Lerp(0.30f, 0.72f, val);
                    if (grit > 0.72f) detailGray = Mathf.Min(0.86f, detailGray + 0.14f);

                    int idx = y * size + x;
                    pix[idx] = new Color(detailGray, detailGray * 0.98f, detailGray * 0.93f, 1f);
                    h[idx] = val + (grit > 0.72f ? 0.25f : 0f);
                }
            }

            detailAlbedo.SetPixels(pix);
            detailAlbedo.Apply(true);
            detailNormal = BuildNormalMapFromHeight(h, size, strength: 4.8f);
            detailNormal.wrapMode = TextureWrapMode.Repeat;
        }

        private static Material CreateTerrainPBRMaterial(float minX, float minZ)
        {
            GenerateTerrainTexturesInternal(minX, minZ, out Texture2D albedo, out Texture2D normalMap);
            GenerateSoilDetailTextures(out Texture2D detailAlbedo, out Texture2D detailNormal);

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(urpLit);
            mat.color = Color.white;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
            else mat.mainTexture = albedo;

            if (mat.HasProperty("_BumpMap"))
            {
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap", normalMap);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.25f);
            }
            if (mat.HasProperty("_DetailAlbedoMap"))
            {
                mat.EnableKeyword("_DETAIL_MULX2");
                mat.SetTexture("_DetailAlbedoMap", detailAlbedo);
                mat.SetTextureScale("_DetailAlbedoMap", new Vector2(44f, 44f));
            }
            if (mat.HasProperty("_DetailNormalMap"))
            {
                mat.SetTexture("_DetailNormalMap", detailNormal);
                mat.SetTextureScale("_DetailNormalMap", new Vector2(44f, 44f));
                if (mat.HasProperty("_DetailNormalMapScale")) mat.SetFloat("_DetailNormalMapScale", 1.35f);
            }
            // Brillo húmedo realista por la lluvia nocturna (refleja linterna y relámpagos)
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.44f);

            return mat;
        }

        private static void GenerateTerrainTexturesInternal(float minX, float minZ, out Texture2D albedo, out Texture2D normalMap)
        {
            int texRes = 512;
            albedo = new Texture2D(texRes, texRes, TextureFormat.RGBA32, true);
            albedo.wrapMode = TextureWrapMode.Clamp;
            albedo.filterMode = FilterMode.Bilinear;

            float[] microHeight = new float[texRes * texRes];
            Color[] colors = new Color[texRes * texRes];

            // Paleta realista de bosque húmedo nocturno
            Color mudDark     = new Color(0.11f, 0.085f, 0.062f);
            Color mudWet      = new Color(0.075f, 0.060f, 0.045f);
            Color gravelStone = new Color(0.20f, 0.19f, 0.165f);
            Color pineNeedles = new Color(0.11f, 0.092f, 0.055f);
            Color forestMoss  = new Color(0.055f, 0.095f, 0.048f);
            Color deepSoil    = new Color(0.042f, 0.052f, 0.038f);

            for (int y = 0; y < texRes; y++)
            {
                float tz = y / (float)(texRes - 1);
                float wz = minZ + tz * TerrainSize;
                for (int x = 0; x < texRes; x++)
                {
                    float tx = x / (float)(texRes - 1);
                    float wx = minX + tx * TerrainSize;

                    float trail = SampleTrailMask(wx, wz);

                    float nLarge = Mathf.PerlinNoise(wx * 0.22f + 12f, wz * 0.22f + 33f);
                    float nMed   = Mathf.PerlinNoise(wx * 0.85f + 57f, wz * 0.85f + 19f);
                    float nFine  = Mathf.PerlinNoise(wx * 3.1f  + 7f,  wz * 3.1f  + 81f);
                    float pebbles= Mathf.PerlinNoise(wx * 5.8f  + 91f, wz * 5.8f  + 14f);

                    // Suelo de bosque fuera del camino: mezcla de musgo oscuro, tierra y agujas de pino
                    Color forestCol = Color.Lerp(deepSoil, forestMoss, SmoothRange(0.25f, 0.78f, nLarge));
                    forestCol = Color.Lerp(forestCol, pineNeedles, SmoothRange(0.45f, 0.85f, nMed) * 0.72f);

                    // Camino forestal real: barro húmedo con gravilla fina y rodadas sutiles
                    float rutPattern = Mathf.Sin(trail * Mathf.PI * 2.5f + nLarge * 1.8f) * 0.5f + 0.5f;
                    Color roadCol = Color.Lerp(mudWet, mudDark, rutPattern);
                    if (pebbles > 0.66f)
                    {
                        roadCol = Color.Lerp(roadCol, gravelStone, (pebbles - 0.66f) * 2.4f);
                    }

                    // Mezcla orgánica entre suelo de bosque y camino
                    float blend = SmoothRange(0.08f, 0.88f, trail + (nMed - 0.5f) * 0.22f);
                    Color finalCol = Color.Lerp(forestCol, roadCol, blend);

                    // Micro variación de detalle (hojas, piedras, humedad)
                    finalCol *= Mathf.Lerp(0.76f, 1.24f, nFine);
                    finalCol.a = 1f;

                    int idx = y * texRes + x;
                    colors[idx] = finalCol;
                    microHeight[idx] = (nMed * 0.55f + nFine * 0.30f + pebbles * 0.15f) * (blend > 0.5f ? 0.9f : 1.15f);
                }
            }

            albedo.SetPixels(colors);
            albedo.Apply(true);

            // Generar Normal Map en espacio tangente para que la linterna saque relieve real al barro y tierra
            normalMap = BuildNormalMapFromHeight(microHeight, texRes, strength: 3.4f);
        }

        private static Texture2D BuildNormalMapFromHeight(float[] heights, int size, float strength)
        {
            Texture2D normalTex = new Texture2D(size, size, TextureFormat.RGBA32, true, true);
            normalTex.wrapMode = TextureWrapMode.Clamp;
            Color[] pix = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                int ym = Mathf.Max(0, y - 1);
                int yp = Mathf.Min(size - 1, y + 1);
                for (int x = 0; x < size; x++)
                {
                    int xm = Mathf.Max(0, x - 1);
                    int xp = Mathf.Min(size - 1, x + 1);

                    float dx = (heights[y * size + xp] - heights[y * size + xm]) * strength;
                    float dy = (heights[yp * size + x] - heights[ym * size + x]) * strength;
                    Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                    pix[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }

            normalTex.SetPixels(pix);
            normalTex.Apply(true);
            return normalTex;
        }

        // ─── 2. PASTO Y HELECHOS 3D REALES COMBINADOS (1 DRAW CALL) ───────────

        public static Mesh GenerateGrassMesh()
        {
            List<Vector3> verts = new List<Vector3>(12000);
            List<Vector2> uvs   = new List<Vector2>(12000);
            List<Vector3> norms = new List<Vector3>(12000);
            List<int> tris      = new List<int>(18000);

            System.Random rng = new System.Random(2026);
            int placed = 0;

            // Colocar 1,100 matas de pasto/helecho densas en los bordes del camino expandido y colinas (1 solo Draw Call)
            for (int attempt = 0; attempt < 4600 && placed < 1100; attempt++)
            {
                float wx = (float)(rng.NextDouble() * 94.0 - 47.0);
                float wz = (float)(rng.NextDouble() * 88.0 - 29.0);
                float trail = SampleTrailMask(wx, wz);

                if (trail > 0.62f) continue;

                bool isRoadEdge = trail > 0.06f && trail <= 0.62f;
                if (!isRoadEdge && rng.NextDouble() > 0.42) continue;

                float wy = SampleTerrainHeight(wx, wz) - 0.05f;
                float width  = isRoadEdge ? Mathf.Lerp(0.55f, 1.05f, (float)rng.NextDouble()) : Mathf.Lerp(0.85f, 1.55f, (float)rng.NextDouble());
                float height = isRoadEdge ? Mathf.Lerp(0.42f, 0.88f, (float)rng.NextDouble()) : Mathf.Lerp(0.55f, 1.18f, (float)rng.NextDouble());
                float yaw    = (float)(rng.NextDouble() * 180.0);

                Vector3 center = new Vector3(wx, wy, wz);
                Vector3 upNormal = Vector3.Lerp(Vector3.up, SampleTerrainNormal(wx, wz), 0.5f).normalized;

                for (int blade = 0; blade < 3; blade++)
                {
                    float ang = (yaw + blade * 60f) * Mathf.Deg2Rad;
                    Vector3 right = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * (width * 0.5f);
                    Vector3 up = upNormal * height;
                    Vector3 lean = new Vector3(-right.z, 0f, right.x) * 0.14f;

                    int baseIdx = verts.Count;
                    verts.Add(center - right);
                    verts.Add(center + right);
                    verts.Add(center + right + up + lean);
                    verts.Add(center - right + up + lean);

                    uvs.Add(new Vector2(0f, 0f));
                    uvs.Add(new Vector2(1f, 0f));
                    uvs.Add(new Vector2(1f, 1f));
                    uvs.Add(new Vector2(0f, 1f));

                    norms.Add(upNormal);
                    norms.Add(upNormal);
                    norms.Add(upNormal);
                    norms.Add(upNormal);

                    tris.Add(baseIdx); tris.Add(baseIdx + 2); tris.Add(baseIdx + 1);
                    tris.Add(baseIdx); tris.Add(baseIdx + 3); tris.Add(baseIdx + 2);
                }

                placed++;
            }

            Mesh grassMesh = new Mesh();
            grassMesh.name = "ForestBatchedGrassMesh";
            grassMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            grassMesh.SetVertices(verts);
            grassMesh.SetUVs(0, uvs);
            grassMesh.SetNormals(norms);
            grassMesh.SetTriangles(tris, 0);
            grassMesh.RecalculateBounds();
            return grassMesh;
        }

        public static GameObject BuildBatchedForestGrass(Transform parent, Mesh existingMesh = null, Material existingMat = null)
        {
            Material grassMat = existingMat;
            if (grassMat == null)
            {
                Texture2D grassTex = GenerateGrassTuftTexture(128);
                Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                grassMat = new Material(urpLit);
                grassMat.color = new Color(0.75f, 0.82f, 0.68f, 1f);
                if (grassMat.HasProperty("_BaseMap")) grassMat.SetTexture("_BaseMap", grassTex);
                else grassMat.mainTexture = grassTex;

                if (grassMat.HasProperty("_AlphaClip"))
                {
                    grassMat.SetFloat("_AlphaClip", 1f);
                    grassMat.EnableKeyword("_ALPHATEST_ON");
                }
                if (grassMat.HasProperty("_Cutoff")) grassMat.SetFloat("_Cutoff", 0.35f);
                if (grassMat.HasProperty("_Cull")) grassMat.SetFloat("_Cull", 0f);
                if (grassMat.HasProperty("_Smoothness")) grassMat.SetFloat("_Smoothness", 0.08f);
            }

            Mesh grassMesh = existingMesh != null ? existingMesh : GenerateGrassMesh();

            GameObject grassObj = new GameObject("Forest_GrassAndFerns_Batched");
            grassObj.transform.SetParent(parent, false);

            MeshFilter mf = grassObj.AddComponent<MeshFilter>();
            mf.sharedMesh = grassMesh;
            MeshRenderer mr = grassObj.AddComponent<MeshRenderer>();
            mr.sharedMaterial = grassMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            return grassObj;
        }

        public static Texture2D GenerateGrassTuftTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.wrapMode = TextureWrapMode.Clamp;
            Color[] pix = new Color[size * size];
            for (int i = 0; i < pix.Length; i++) pix[i] = new Color(0.06f, 0.11f, 0.05f, 0f);

            System.Random rng = new System.Random(8842);
            // Dibujar 19 briznas curvadas de hierba silvestre y helechos
            for (int b = 0; b < 19; b++)
            {
                float startX = Mathf.Lerp(size * 0.14f, size * 0.86f, (b + (float)rng.NextDouble() * 0.6f) / 19f);
                float bladeH = Mathf.Lerp(size * 0.45f, size * 0.94f, (float)rng.NextDouble());
                float curve  = Mathf.Lerp(-size * 0.24f, size * 0.24f, (float)rng.NextDouble());
                float baseW  = Mathf.Lerp(2.4f, 4.6f, (float)rng.NextDouble());
                bool dryTip  = rng.NextDouble() < 0.35;

                Color rootCol = new Color(0.045f, 0.08f, 0.038f, 1f);
                Color tipCol  = dryTip ? new Color(0.24f, 0.23f, 0.12f, 1f) : new Color(0.12f, 0.21f, 0.085f, 1f);

                for (int y = 0; y < bladeH && y < size; y++)
                {
                    float t = y / bladeH;
                    float cx = startX + curve * (t * t);
                    float halfW = baseW * (1f - t * 0.88f);
                    Color c = Color.Lerp(rootCol, tipCol, t);

                    int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - halfW));
                    int x1 = Mathf.Min(size - 1, Mathf.CeilToInt(cx + halfW));
                    for (int x = x0; x <= x1; x++)
                    {
                        pix[y * size + x] = c;
                    }
                }
            }

            tex.SetPixels(pix);
            tex.Apply(true);
            return tex;
        }

        // ─── 3. PUESTO DEL GUARDABOSQUES + CERCAS FORESTALES + PORTÓN ────────

        public static Transform BuildRangerOutpost(Transform parent, Material woodMat, Material metalMat, out Vector3 tableNotePos, GameObject lanternPropPrefab = null, GameObject outpostPropPrefab = null)
        {
            // Colocado a la izquierda justo adelante del inicio del camino forestal largo
            Vector3 outpostPos = new Vector3(-5.2f, SampleTerrainHeight(-5.2f, -14.5f), -14.5f);
            GameObject outpost = new GameObject("Forest_RangerOutpost");
            outpost.transform.SetParent(parent, false);
            outpost.transform.position = outpostPos;
            outpost.transform.rotation = Quaternion.Euler(0f, 36f, 0f);

            Vector3 lanternLocalPos;
            Vector3 noteLocalPos;

            if (outpostPropPrefab != null)
            {
                // Usar el modelo 3D real del Refugio del Guardabosques (3.3m de alto)
                GameObject realOutpost = Object.Instantiate(outpostPropPrefab, outpost.transform);
                realOutpost.name = "Outpost_RealModel";
                realOutpost.transform.localPosition = Vector3.zero;
                realOutpost.transform.localRotation = Quaternion.identity;
                realOutpost.transform.localScale = Vector3.one;
                foreach (Collider c in realOutpost.GetComponentsInChildren<Collider>(true)) DestroySafe(c);

                // Colisionador ajustado a la banca/mesa real del Outpost (X: +0.25..+1.15, Z: -1.6..+1.6, Y top: 1.004)
                BoxCollider deskCol = outpost.AddComponent<BoxCollider>();
                deskCol.center = new Vector3(0.68f, 0.50f, 0f);
                deskCol.size = new Vector3(0.95f, 1.00f, 3.2f);

                // Pared trasera sólida del refugio (impide tomar la nota a través de las tablas por detrás)
                GameObject backWall = new GameObject("OutpostBackWall");
                backWall.transform.SetParent(outpost.transform, false);
                BoxCollider wallCol = backWall.AddComponent<BoxCollider>();
                wallCol.center = new Vector3(1.18f, 1.35f, 0f);
                wallCol.size = new Vector3(0.24f, 2.70f, 3.4f);

                lanternLocalPos = new Vector3(0.62f, 1.005f,  0.55f);
                noteLocalPos    = new Vector3(0.60f, 1.015f, -0.25f);
            }
            else
            {
                // Respaldo modular de madera si aún no se asignó el prefab real del refugio
                CreateSolidBox(outpost.transform, "Post_FL", new Vector3(-1.35f, 1.35f,  1.05f), new Vector3(0.18f, 2.7f, 0.18f), Quaternion.identity, woodMat);
                CreateSolidBox(outpost.transform, "Post_FR", new Vector3( 1.35f, 1.35f,  1.05f), new Vector3(0.18f, 2.7f, 0.18f), Quaternion.identity, woodMat);
                CreateSolidBox(outpost.transform, "Post_BL", new Vector3(-1.35f, 1.20f, -1.05f), new Vector3(0.18f, 2.4f, 0.18f), Quaternion.identity, woodMat);
                CreateSolidBox(outpost.transform, "Post_BR", new Vector3( 1.35f, 1.20f, -1.05f), new Vector3(0.18f, 2.4f, 0.18f), Quaternion.identity, woodMat);

                CreateSolidBox(outpost.transform, "RoofSlab", new Vector3(0f, 2.62f, 0f), new Vector3(3.3f, 0.14f, 2.7f), Quaternion.Euler(8f, 0f, 0f), woodMat);
                CreateSolidBox(outpost.transform, "BackWallA", new Vector3(-0.4f, 1.15f, -1.05f), new Vector3(1.8f, 0.28f, 0.08f), Quaternion.Euler(0f, 0f, 2f), woodMat);
                CreateSolidBox(outpost.transform, "BackWallB", new Vector3( 0.2f, 1.60f, -1.05f), new Vector3(2.2f, 0.26f, 0.08f), Quaternion.Euler(0f, 0f, -1.5f), woodMat);

                CreateSolidBox(outpost.transform, "TableTop",  new Vector3(0.15f, 0.88f, 0.15f), new Vector3(1.75f, 0.10f, 0.85f), Quaternion.identity, woodMat);
                CreateSolidBox(outpost.transform, "TableLeg1", new Vector3(-0.62f, 0.44f, 0.48f), new Vector3(0.10f, 0.88f, 0.10f), Quaternion.identity, woodMat);
                CreateSolidBox(outpost.transform, "TableLeg2", new Vector3( 0.92f, 0.44f, 0.48f), new Vector3(0.10f, 0.88f, 0.10f), Quaternion.identity, woodMat);
                CreateSolidBox(outpost.transform, "TableLeg3", new Vector3(-0.62f, 0.44f,-0.18f), new Vector3(0.10f, 0.88f, 0.10f), Quaternion.identity, woodMat);
                CreateSolidBox(outpost.transform, "TableLeg4", new Vector3( 0.92f, 0.44f,-0.18f), new Vector3(0.10f, 0.88f, 0.10f), Quaternion.identity, woodMat);

                lanternLocalPos = new Vector3(-0.40f, 0.93f, 0.18f);
                noteLocalPos    = new Vector3( 0.28f, 0.945f, 0.16f);
            }

            // Farol cálido encendido sobre la mesa (usa el modelo 3D real si está asignado, o respaldo)
            if (lanternPropPrefab != null)
            {
                GameObject realLantern = Object.Instantiate(lanternPropPrefab, outpost.transform);
                realLantern.name = "Outpost_RealLantern";
                realLantern.transform.localPosition = lanternLocalPos;
                realLantern.transform.localRotation = Quaternion.Euler(0f, -25f, 0f);
                realLantern.transform.localScale = Vector3.one * 0.95f;
                foreach (Collider c in realLantern.GetComponentsInChildren<Collider>(true)) DestroySafe(c);
            }
            else
            {
                Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                Material warmGlass = new Material(urpLit);
                warmGlass.color = new Color(1f, 0.82f, 0.45f);
                if (warmGlass.HasProperty("_EmissionColor"))
                {
                    warmGlass.EnableKeyword("_EMISSION");
                    warmGlass.SetColor("_EmissionColor", new Color(1.0f, 0.65f, 0.22f) * 2.2f);
                }

                CreateNoCol(outpost.transform, PrimitiveType.Cylinder, "LanternBase",  lanternLocalPos + new Vector3(0f, 0.05f, 0f), new Vector3(0.18f, 0.04f, 0.18f), Quaternion.identity, metalMat);
                CreateNoCol(outpost.transform, PrimitiveType.Cylinder, "LanternGlass", lanternLocalPos + new Vector3(0f, 0.19f, 0f), new Vector3(0.13f, 0.12f, 0.13f), Quaternion.identity, warmGlass);
                CreateNoCol(outpost.transform, PrimitiveType.Cylinder, "LanternCap",   lanternLocalPos + new Vector3(0f, 0.32f, 0f), new Vector3(0.19f, 0.04f, 0.19f), Quaternion.identity, metalMat);
            }

            GameObject lampLightObj = new GameObject("Outpost_WarmLanternLight");
            lampLightObj.transform.SetParent(outpost.transform, false);
            lampLightObj.transform.localPosition = lanternLocalPos + new Vector3(0f, 0.23f, 0f);
            Light l = lampLightObj.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1.0f, 0.68f, 0.34f);
            l.range = 10.5f;
            l.intensity = 2.4f;
            l.shadows = LightShadows.None;
            lampLightObj.AddComponent<GentleLanternFlicker>();

            tableNotePos = outpost.transform.TransformPoint(noteLocalPos);
            return outpost.transform;
        }

        public static void BuildRoadsideFences(Transform parent, Material woodMat)
        {
            GameObject fenceRoot = new GameObject("Forest_RusticFences");
            fenceRoot.transform.SetParent(parent, false);

            // Tramos de cerca rústica de madera desgastada a lo largo del camino de entrada expandido
            BuildFenceSegment(fenceRoot.transform, woodMat, new Vector3(4.2f, 0f, -21f), new Vector3(4.8f, 0f, -5.5f), posts: 6, brokenIndex: 3);
            BuildFenceSegment(fenceRoot.transform, woodMat, new Vector3(-3.8f, 0f, -8.0f), new Vector3(-2.6f, 0f, 7.5f), posts: 6, brokenIndex: 2);

            // Pequeños tramos de cerca guiando el inicio de los 3 senderos en el cruce (z=16)
            BuildFenceSegment(fenceRoot.transform, woodMat, new Vector3(-6.8f, 0f, 17.5f), new Vector3(-11.5f, 0f, 22.0f), posts: 3, brokenIndex: -1);
            BuildFenceSegment(fenceRoot.transform, woodMat, new Vector3( 6.8f, 0f, 17.5f), new Vector3( 11.5f, 0f, 22.0f), posts: 3, brokenIndex: 1);
        }

        private static void BuildFenceSegment(Transform parent, Material woodMat, Vector3 startXZ, Vector3 endXZ, int posts, int brokenIndex)
        {
            Vector3[] postTops = new Vector3[posts];
            for (int i = 0; i < posts; i++)
            {
                float t = posts > 1 ? i / (float)(posts - 1) : 0f;
                Vector3 p = Vector3.Lerp(startXZ, endXZ, t);
                p.y = SampleTerrainHeight(p.x, p.z);

                bool isBroken = (i == brokenIndex);
                Quaternion tilt = isBroken
                    ? Quaternion.Euler(Random.Range(-18f, 18f), Random.Range(0f, 360f), Random.Range(-22f, 22f))
                    : Quaternion.Euler(Random.Range(-4f, 4f), Random.Range(0f, 360f), Random.Range(-4f, 4f));

                float h = isBroken ? 0.85f : 1.15f;
                CreateSolidBox(parent, $"FencePost_{i}", p + Vector3.up * (h * 0.5f - 0.08f), new Vector3(0.14f, h, 0.14f), tilt, woodMat);
                postTops[i] = p + Vector3.up * (h - 0.18f);
            }

            // Travesaños horizontales entre postes
            for (int i = 0; i < posts - 1; i++)
            {
                if (i == brokenIndex) continue; // Hueco roto intencional
                Vector3 a = postTops[i];
                Vector3 b = postTops[i + 1];
                float len = Vector3.Distance(a, b);
                Vector3 mid = (a + b) * 0.5f;
                Quaternion rot = Quaternion.LookRotation((b - a).normalized);

                CreateNoCol(parent, PrimitiveType.Cube, $"RailTop_{i}", mid, new Vector3(0.07f, 0.09f, len), rot, woodMat);
                CreateNoCol(parent, PrimitiveType.Cube, $"RailLow_{i}", mid - Vector3.up * 0.42f, new Vector3(0.07f, 0.09f, len), rot, woodMat);
            }
        }

        public static GameObject BuildExitCheckpointGate(Transform parent, Material woodMat, Material metalMat, Material glowMat)
        {
            Vector3 pos = new Vector3(0f, SampleTerrainHeight(0f, 52f), 52f);
            GameObject gate = new GameObject("Forest_ExitCheckpointGate");
            gate.transform.SetParent(parent, false);
            gate.transform.position = pos;

            // Dos torres/pilares robustos de madera con refuerzos diagonales
            CreateSolidBox(gate.transform, "PillarL", new Vector3(-2.3f, 2.1f, 0f), new Vector3(0.36f, 4.2f, 0.36f), Quaternion.identity, woodMat);
            CreateSolidBox(gate.transform, "PillarR", new Vector3( 2.3f, 2.1f, 0f), new Vector3(0.36f, 4.2f, 0.36f), Quaternion.identity, woodMat);
            CreateSolidBox(gate.transform, "TopBeam", new Vector3(0f, 4.05f, 0f), new Vector3(5.6f, 0.38f, 0.44f), Quaternion.identity, woodMat);
            CreateSolidBox(gate.transform, "RoofCap", new Vector3(0f, 4.42f, 0f), new Vector3(6.1f, 0.16f, 1.35f), Quaternion.Euler(6f, 0f, 0f), metalMat);

            // Reja metálica cerrada (con colisión sólida para evitar cruzar más allá del portón al vacío)
            CreateSolidBox(gate.transform, "GateBarL", new Vector3(-1.12f, 1.45f, 0f), new Vector3(2.15f, 2.7f, 0.12f), Quaternion.identity, metalMat);
            CreateSolidBox(gate.transform, "GateBarR", new Vector3( 1.12f, 1.45f, 0f), new Vector3(2.15f, 2.7f, 0.12f), Quaternion.identity, metalMat);

            // Cartel luminoso verde-ámbar de salida del sector forestal
            CreateNoCol(gate.transform, PrimitiveType.Cube, "ExitSignHousing", new Vector3(0f, 3.62f, -0.25f), new Vector3(1.65f, 0.38f, 0.14f), Quaternion.identity, metalMat);
            CreateNoCol(gate.transform, PrimitiveType.Cube, "ExitSignLight",   new Vector3(0f, 3.62f, -0.31f), new Vector3(1.45f, 0.24f, 0.05f), Quaternion.identity, glowMat);

            GameObject lightObj = new GameObject("ExitGate_Beacon");
            lightObj.transform.SetParent(gate.transform, false);
            lightObj.transform.localPosition = new Vector3(0f, 3.25f, -0.7f);
            Light l = lightObj.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(0.50f, 0.95f, 0.58f);
            l.range = 14f;
            l.intensity = 2.2f;
            l.shadows = LightShadows.None;

            return gate;
        }

        // ─── 4. NIEBLA BAJA VOLUMÉTRICA + MOTAS SUAVES (SIN CUADROS BLANCOS) ─

        public static void BuildAtmosphericMist(Transform parent, Material existingMistMat = null, Material existingDustMat = null)
        {
            Material mistMat = existingMistMat;
            Material dustMat = existingDustMat;

            if (mistMat == null || dustMat == null)
            {
                Texture2D softCircle = GenerateSoftRadialTexture(64);
                Shader pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
                if (pShader == null) return;

                if (mistMat == null)
                {
                    mistMat = new Material(pShader);
                    if (mistMat.HasProperty("_BaseMap")) mistMat.SetTexture("_BaseMap", softCircle);
                    else mistMat.mainTexture = softCircle;
                    if (mistMat.HasProperty("_Surface")) mistMat.SetFloat("_Surface", 1f);
                    if (mistMat.HasProperty("_Blend"))   mistMat.SetFloat("_Blend", 0f);
                    mistMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    mistMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    mistMat.SetInt("_ZWrite", 0);
                    mistMat.renderQueue = 3000;
                    mistMat.color = new Color(0.55f, 0.64f, 0.62f, 0.075f);
                }

                if (dustMat == null)
                {
                    dustMat = new Material(mistMat);
                    dustMat.color = new Color(0.85f, 0.90f, 0.80f, 0.35f);
                }
            }

            // A) Niebla baja deslizándose suavemente sobre el suelo del bosque
            GameObject mistObj = new GameObject("Forest_GroundMistWisps");
            mistObj.transform.SetParent(parent, false);
            mistObj.transform.position = new Vector3(0f, 1.2f, 16f);
            ParticleSystem mistPs = mistObj.AddComponent<ParticleSystem>();
            var mm = mistPs.main;
            mm.loop = true;
            mm.startLifetime = new ParticleSystem.MinMaxCurve(9f, 15f);
            mm.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
            mm.startSize = new ParticleSystem.MinMaxCurve(4.2f, 8.2f);
            mm.maxParticles = 60;
            mm.startColor = new Color(0.60f, 0.70f, 0.68f, 0.14f);
            mm.simulationSpace = ParticleSystemSimulationSpace.World;

            var me = mistPs.emission;
            me.rateOverTime = 4.5f;
            var ms = mistPs.shape;
            ms.shapeType = ParticleSystemShapeType.Box;
            ms.scale = new Vector3(64f, 1.6f, 76f);

            var mCol = mistPs.colorOverLifetime;
            mCol.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.35f), new GradientAlphaKey(1f, 0.65f), new GradientAlphaKey(0f, 1f) }
            );
            mCol.color = g;
            mistObj.GetComponent<ParticleSystemRenderer>().sharedMaterial = mistMat;

            // B) Motas redondas muy tenues flotando en la noche (cero píxeles cuadrados)
            GameObject dustObj = new GameObject("Forest_SoftNightDust");
            dustObj.transform.SetParent(parent, false);
            dustObj.transform.position = new Vector3(0f, 2.0f, 10f);
            ParticleSystem dustPs = dustObj.AddComponent<ParticleSystem>();
            var dm = dustPs.main;
            dm.loop = true;
            dm.startLifetime = new ParticleSystem.MinMaxCurve(6f, 11f);
            dm.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
            dm.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
            dm.maxParticles = 65;
            dm.startColor = new Color(0.82f, 0.88f, 0.78f, 0.26f);

            var de = dustPs.emission;
            de.rateOverTime = 7f;
            var ds = dustPs.shape;
            ds.shapeType = ParticleSystemShapeType.Box;
            ds.scale = new Vector3(32f, 3.8f, 38f);
            var dCol = dustPs.colorOverLifetime;
            dCol.enabled = true;
            dCol.color = g;
            dustObj.GetComponent<ParticleSystemRenderer>().sharedMaterial = dustMat;
        }

        public static Texture2D GenerateSoftRadialTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            Color[] pix = new Color[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a); // Smoothstep suave
                    pix[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(pix);
            tex.Apply();
            return tex;
        }

        private static void CreateSolidBox(Transform parent, string name, Vector3 localPos, Vector3 scale, Quaternion rot, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.transform.localRotation = rot;
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private static void CreateNoCol(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 scale, Quaternion rot, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.transform.localRotation = rot;
            Collider c = go.GetComponent<Collider>();
            if (c != null) DestroySafe(c);
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private static void DestroySafe(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }

        /// <summary>
        /// Parpadeo cálido y natural para el farol del refugio del guardabosques.
        /// </summary>
        private class GentleLanternFlicker : MonoBehaviour
        {
            private Light targetLight;
            private float baseIntensity = 2.4f;

            private void Start()
            {
                targetLight = GetComponent<Light>();
                if (targetLight != null) baseIntensity = targetLight.intensity;
            }

            private void Update()
            {
                if (targetLight == null) return;
                float n = Mathf.PerlinNoise(Time.time * 3.8f, 4.2f);
                targetLight.intensity = baseIntensity * Mathf.Lerp(0.86f, 1.12f, n);
            }
        }
    }
}
