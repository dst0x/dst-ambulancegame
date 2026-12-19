// Ambulance Simulator 3D — Unity asli, prosedural satu script, tanpa aset eksternal.
// Visual: kota anime detail elegan, rumah 3D real, ambulans chibi, pejalan kaki
// chibi, polisi lalu lintas, kucing menyeberang, lalu lintas kartun.
// Kontrol: WASD/panah kemudi, Space rem, L sirene, C kamera, R reset,
//          tombol sentuh di layar untuk Android.
using System.Collections.Generic;
using UnityEngine;

public class AmbulanceGame : MonoBehaviour
{
    const float City = 180f, Block = 54f;
    Transform amb, marker, patient, cam;
    Light lightRed, lightBlue;
    Renderer barR, barB;
    AudioSource sirenAudio;
    readonly List<Bounds> colliders = new List<Bounds>();
    readonly List<Transform> clouds = new List<Transform>();
    readonly List<Transform> flags = new List<Transform>();
    readonly List<Pedestrian> peds = new List<Pedestrian>();
    readonly List<TrafficCar> traffic = new List<TrafficCar>();
    Transform cat, policeArm, fountain;
    float speed, heading = Mathf.PI, steer, timeLeft, flash;
    int score, saved, camMode;
    bool playing, siren, antar;
    Vector3 target;
    static readonly Vector3 Hospital = new Vector3(Block, 0, -Block - 17);
    string message = ""; float messageUntil;
    float touchGasUntil, touchBrakeUntil, touchLeftUntil, touchRightUntil;
    System.Random rng = new System.Random(11);

    class Pedestrian { public Transform root, armL, armR, legL, legR; public Vector3 a, b; public float t, speed, phase; }
    class TrafficCar { public Transform root; public Vector3 dir; public float speed; }

    // ---------- material & primitive helpers (material dipakai ulang) ----------
    static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
    static Material Mat(Color c)
    {
        string k = c.r.ToString("F2") + c.g.ToString("F2") + c.b.ToString("F2");
        if (!Mats.TryGetValue(k, out var m))
        {
            m = new Material(Shader.Find("Standard")) { color = c };
            m.SetFloat("_Glossiness", .35f);
            Mats[k] = m;
        }
        return m;
    }
    static Material GlassMat()
    {
        if (!Mats.TryGetValue("glass", out var m))
        {
            m = new Material(Shader.Find("Standard")) { color = new Color(.45f, .72f, .95f) };
            m.SetFloat("_Glossiness", .95f); m.SetFloat("_Metallic", .35f);
            Mats["glass"] = m;
        }
        return m;
    }
    static GameObject Prim(PrimitiveType t, string n, Vector3 size, Vector3 pos, Material m, Transform parent = null)
    {
        var g = GameObject.CreatePrimitive(t);
        g.name = n; g.transform.localScale = size; g.transform.localPosition = pos;
        g.GetComponent<Renderer>().material = m;
        Destroy(g.GetComponent<Collider>());
        if (parent != null) g.transform.SetParent(parent, false);
        return g;
    }
    static GameObject Box(string n, Vector3 size, Vector3 pos, Color c, Transform parent = null)
        => Prim(PrimitiveType.Cube, n, size, pos, Mat(c), parent);
    static GameObject Sph(string n, Vector3 size, Vector3 pos, Color c, Transform parent = null)
        => Prim(PrimitiveType.Sphere, n, size, pos, Mat(c), parent);
    static GameObject Cyl(string n, Vector3 size, Vector3 pos, Color c, Transform parent = null)
        => Prim(PrimitiveType.Cylinder, n, size, pos, Mat(c), parent);

    // Tekstur fasad prosedural: dinding + jendela berbingkai dengan pantulan diagonal.
    static Material FacadeMat(Color wall, Color win, int cols, int rows, float litRatio)
    {
        string k = "fac" + wall.r.ToString("F2") + wall.g.ToString("F2") + wall.b.ToString("F2") + cols + "x" + rows;
        if (Mats.TryGetValue(k, out var m)) return m;
        int W = 256, H = 256;
        var tex = new Texture2D(W, H);
        var px = new Color[W * H];
        var r = new System.Random(cols * 100 + rows);
        for (int i = 0; i < px.Length; i++) px[i] = wall;
        int cw = W / cols, ch = H / rows;
        for (int cx = 0; cx < cols; cx++) for (int cy = 0; cy < rows; cy++)
        {
            bool lit = r.NextDouble() < litRatio;
            Color wc = lit ? new Color(1f, .85f, .55f) : win;
            int x0 = cx * cw + cw / 5, x1 = (cx + 1) * cw - cw / 5;
            int y0 = cy * ch + ch / 4, y1 = (cy + 1) * ch - ch / 5;
            for (int x = x0; x < x1; x++) for (int y = y0; y < y1; y++)
            {
                bool frame = x == x0 || x == x1 - 1 || y == y0 || y == y1 - 1 || x == (x0 + x1) / 2;
                bool shine = !lit && (x - x0) + (y - y0) < (x1 - x0) / 2;
                px[y * W + x] = frame ? new Color(.92f, .94f, .96f)
                    : shine ? Color.Lerp(wc, Color.white, .45f) : wc;
            }
        }
        tex.SetPixels(px); tex.Apply();
        m = new Material(Shader.Find("Standard")) { mainTexture = tex };
        m.SetFloat("_Glossiness", .55f);
        Mats[k] = m;
        return m;
    }
    // Atap pelana (prisma segitiga) sebagai mesh.
    static GameObject PitchedRoof(string n, float w, float h, float d, Vector3 pos, Color c, Transform parent)
    {
        var g = new GameObject(n);
        g.transform.localPosition = pos;
        if (parent != null) g.transform.SetParent(parent, false);
        float x = w / 2, z = d / 2;
        var v = new[]
        {
            new Vector3(-x,0,-z), new Vector3(x,0,-z), new Vector3(0,h,-z),
            new Vector3(-x,0, z), new Vector3(x,0, z), new Vector3(0,h, z)
        };
        var tris = new[]
        {
            0,2,1, 3,4,5,          // segitiga depan/belakang
            0,3,5, 0,5,2,          // lereng kiri
            1,2,5, 1,5,4,          // lereng kanan
            0,1,4, 0,4,3           // bawah
        };
        var mesh = new Mesh { vertices = v, triangles = tris };
        mesh.RecalculateNormals();
        g.AddComponent<MeshFilter>().mesh = mesh;
        g.AddComponent<MeshRenderer>().material = Mat(c);
        return g;
    }

    void Start()
    {
        cam = Camera.main.transform;
        Camera.main.farClipPlane = 900;
        var sky = new Color(.05f, .38f, .95f);
        Camera.main.backgroundColor = sky;
        RenderSettings.fog = true;
        RenderSettings.fogColor = new Color(.55f, .75f, .98f);
        RenderSettings.fogStartDistance = 160; RenderSettings.fogEndDistance = 520;
        RenderSettings.ambientLight = new Color(.62f, .68f, .78f);
        var sun = new GameObject("Matahari").AddComponent<Light>();
        sun.type = LightType.Directional; sun.intensity = 1.35f;
        sun.color = new Color(1f, .97f, .9f);
        sun.transform.rotation = Quaternion.Euler(52, -38, 0);
        sun.shadows = LightShadows.Soft;
        BuildSky(); BuildCity(); BuildAmbulance(); BuildMarker(); BuildPeople(); BuildTraffic();
        sirenAudio = gameObject.AddComponent<AudioSource>();
        sirenAudio.loop = true; sirenAudio.volume = .12f;
        sirenAudio.clip = SirenClip();
    }

    AudioClip SirenClip()
    {
        int rate = 22050, len = rate * 2;
        var data = new float[len];
        for (int i = 0; i < len; i++)
            data[i] = Mathf.Sin(2 * Mathf.PI * (720 + Mathf.Sin(i * 2f * Mathf.PI / rate * .5f) * 260) * i / rate) * .5f;
        var clip = AudioClip.Create("sirene", len, 1, rate, false);
        clip.SetData(data, 0); return clip;
    }

    void BuildSky()
    {
        // Matahari kartun + awan putih besar melayang.
        var sunBall = Sph("Matahari Kartun", Vector3.one * 26, new Vector3(-260, 190, 330), new Color(1f, .85f, .25f));
        sunBall.GetComponent<Renderer>().material.SetColor("_EmissionColor", new Color(.9f, .65f, .1f));
        for (int i = 0; i < 14; i++)
        {
            var cloud = new GameObject("Awan").transform;
            cloud.position = new Vector3(-320 + i * 52 + (float)rng.NextDouble() * 30,
                95 + (float)rng.NextDouble() * 55, -260 + (float)rng.NextDouble() * 560);
            int puffs = 4 + rng.Next(3);
            for (int p = 0; p < puffs; p++)
                Sph("Gumpalan", new Vector3(16 + (float)rng.NextDouble() * 18, 7 + (float)rng.NextDouble() * 5, 11),
                    new Vector3(p * 10 - puffs * 5, (float)rng.NextDouble() * 3, (float)rng.NextDouble() * 6 - 3),
                    Color.white, cloud);
            clouds.Add(cloud);
        }
        // Menara lattice ala Skytree di ujung boulevard.
        var tower = new GameObject("Menara").transform;
        tower.position = new Vector3(0, 0, 300);
        var steel = new Color(.82f, .87f, .94f);
        for (int s = 0; s < 9; s++)
        {
            float y = s * 13f, r0 = Mathf.Lerp(11f, 2.2f, s / 9f), r1 = Mathf.Lerp(11f, 2.2f, (s + 1) / 9f);
            for (int leg = 0; leg < 4; leg++)
            {
                float a = leg * Mathf.PI / 2 + Mathf.PI / 4;
                var p0 = new Vector3(Mathf.Cos(a) * r0, y, Mathf.Sin(a) * r0);
                var p1 = new Vector3(Mathf.Cos(a) * r1, y + 13, Mathf.Sin(a) * r1);
                var seg = Cyl("Kaki Menara", new Vector3(.8f, Vector3.Distance(p0, p1) / 2, .8f), (p0 + p1) / 2, steel, tower);
                seg.transform.localRotation = Quaternion.FromToRotation(Vector3.up, (p1 - p0).normalized);
            }
            var ring = Cyl("Cincin", new Vector3(r1 * 2, .5f, r1 * 2), new Vector3(0, y + 13, 0), steel, tower);
            ring.transform.localScale = new Vector3(r1 * 2, .35f, r1 * 2);
        }
        Cyl("Dek Observasi", new Vector3(11, 3.2f, 11), new Vector3(0, 96, 0), new Color(.35f, .6f, .9f), tower);
        Cyl("Antena", new Vector3(.5f, 22, .5f), new Vector3(0, 138, 0), steel, tower);
        Sph("Lampu Puncak", Vector3.one * 2.2f, new Vector3(0, 161, 0), new Color(1, .3f, .3f), tower);
    }

    void Tree(Vector3 pos, float s)
    {
        var t = new GameObject("Pohon").transform;
        t.position = pos; t.localScale = Vector3.one * s;
        var trunk = new Color(.45f, .28f, .16f);
        Cyl("Batang", new Vector3(.55f, 1.7f, .55f), new Vector3(0, 1.7f, 0), trunk, t);
        foreach (float a in new[] { .7f, 2.4f, 4.2f })
        {
            var br = Cyl("Cabang", new Vector3(.22f, 1.1f, .22f),
                new Vector3(Mathf.Cos(a) * .8f, 3.6f, Mathf.Sin(a) * .8f), trunk, t);
            br.transform.localRotation = Quaternion.Euler(Mathf.Sin(a) * 42, 0, -Mathf.Cos(a) * 42);
        }
        var greens = new[] { new Color(.13f, .55f, .2f), new Color(.2f, .68f, .26f), new Color(.35f, .8f, .32f) };
        Sph("Daun", new Vector3(4.6f, 3.6f, 4.6f), new Vector3(0, 5.4f, 0), greens[0], t);
        Sph("Daun", new Vector3(3.6f, 2.8f, 3.6f), new Vector3(-1.7f, 4.4f, .6f), greens[1], t);
        Sph("Daun", new Vector3(3.6f, 2.8f, 3.6f), new Vector3(1.7f, 4.5f, -.5f), greens[1], t);
        Sph("Daun", new Vector3(3f, 2.4f, 3f), new Vector3(.3f, 6.6f, .4f), greens[2], t);
    }
    void Bush(Vector3 pos, float s, bool flowers)
    {
        Sph("Semak", new Vector3(1.7f * s, 1.05f * s, 1.7f * s), pos + Vector3.up * .45f * s, new Color(.16f, .6f, .24f));
        if (flowers)
            for (int i = 0; i < 5; i++)
                Sph("Bunga", Vector3.one * .3f * s,
                    pos + new Vector3((float)rng.NextDouble() * 1.4f - .7f, .95f * s, (float)rng.NextDouble() * 1.4f - .7f) * s,
                    i % 2 == 0 ? new Color(1f, .55f, .72f) : new Color(1f, .55f, .2f));
    }
    void LampPost(Vector3 pos, float rotY)
    {
        var l = new GameObject("Lampu Jalan").transform;
        l.position = pos; l.rotation = Quaternion.Euler(0, rotY, 0);
        Cyl("Tiang", new Vector3(.16f, 3.4f, .16f), new Vector3(0, 3.4f, 0), new Color(.2f, .24f, .3f), l);
        var arm = Cyl("Lengan", new Vector3(.12f, 1.3f, .12f), new Vector3(1.15f, 6.7f, 0), new Color(.2f, .24f, .3f), l);
        arm.transform.localRotation = Quaternion.Euler(0, 0, 72);
        Box("Kepala Lampu", new Vector3(.85f, .18f, .4f), new Vector3(2.3f, 7.05f, 0), new Color(.25f, .3f, .38f), l);
        Box("Bohlam", new Vector3(.7f, .08f, .3f), new Vector3(2.3f, 6.94f, 0), new Color(1f, .93f, .7f), l);
    }

    // Rumah 3D real: fasad bertekstur, atap genteng pelana, jendela berbingkai,
    // pintu, garasi, balkon, pagar, AC, lampu dinding, halaman.
    void House(float cx, float cz, float rotY)
    {
        var h = new GameObject("Rumah").transform;
        h.position = new Vector3(cx, 0, cz); h.rotation = Quaternion.Euler(0, rotY, 0);
        var walls = new[] { new Color(.96f, .9f, .8f), new Color(.93f, .84f, .74f), new Color(.88f, .9f, .92f), new Color(.95f, .85f, .78f) };
        var roofs = new[] { new Color(.62f, .25f, .18f), new Color(.35f, .4f, .5f), new Color(.5f, .3f, .2f), new Color(.25f, .45f, .42f) };
        Color wall = walls[rng.Next(walls.Length)], roof = roofs[rng.Next(roofs.Length)];
        float w = 11 + (float)rng.NextDouble() * 3, d = 9 + (float)rng.NextDouble() * 2, fh = 6.4f;
        var body = Box("Dinding", new Vector3(w, fh, d), new Vector3(0, fh / 2, 0), wall, h);
        body.GetComponent<Renderer>().material = FacadeMat(wall, new Color(.35f, .55f, .75f), 4, 2, .12f);
        Box("Plint", new Vector3(w + .3f, .7f, d + .3f), new Vector3(0, .35f, 0), new Color(.55f, .52f, .5f), h);
        PitchedRoof("Atap Genteng", w + 1.6f, 3.1f, d + 1.6f, new Vector3(0, fh, 0), roof, h);
        Box("Bubungan", new Vector3(.5f, .35f, d + 1.7f), new Vector3(0, fh + 3.15f, 0), Color.Lerp(roof, Color.black, .25f), h);
        Box("Cerobong", new Vector3(1, 1.8f, 1), new Vector3(w * .28f, fh + 2.6f, -d * .2f), new Color(.6f, .35f, .3f), h);
        // Pintu + kanopi + lampu dinding + tangga teras
        Box("Pintu", new Vector3(1.5f, 2.9f, .16f), new Vector3(-w * .22f, 1.45f, d / 2 + .06f), new Color(.4f, .24f, .14f), h);
        Sph("Gagang", Vector3.one * .16f, new Vector3(-w * .22f + .5f, 1.45f, d / 2 + .2f), new Color(.85f, .7f, .3f), h);
        var canopy = Box("Kanopi", new Vector3(2.6f, .14f, 1.5f), new Vector3(-w * .22f, 3.25f, d / 2 + .75f), roof, h);
        canopy.transform.localRotation = Quaternion.Euler(14, 0, 0);
        Box("Lampu Dinding", new Vector3(.3f, .45f, .3f), new Vector3(-w * .22f + 1.3f, 2.5f, d / 2 + .2f), new Color(1f, .9f, .6f), h);
        Box("Teras", new Vector3(3.2f, .35f, 1.8f), new Vector3(-w * .22f, .18f, d / 2 + .9f), new Color(.75f, .72f, .68f), h);
        // Jendela kaca pantul berbingkai di lantai dasar
        foreach (float wx in new[] { w * .24f })
        {
            Box("Bingkai", new Vector3(2.5f, 1.9f, .14f), new Vector3(wx, 1.9f, d / 2 + .05f), Color.white, h);
            Prim(PrimitiveType.Cube, "Kaca", new Vector3(2.3f, 1.7f, .1f), new Vector3(wx, 1.9f, d / 2 + .1f), GlassMat(), h);
            Box("Ambang", new Vector3(2.7f, .16f, .35f), new Vector3(wx, .9f, d / 2 + .15f), Color.white, h);
        }
        // Balkon lantai atas + pagar besi
        Box("Balkon", new Vector3(3.6f, .25f, 1.5f), new Vector3(w * .18f, 3.55f, d / 2 + .75f), new Color(.8f, .78f, .74f), h);
        for (int i = 0; i < 7; i++)
            Cyl("Pagar Balkon", new Vector3(.07f, .55f, .07f), new Vector3(w * .18f - 1.65f + i * .55f, 4.2f, d / 2 + 1.42f), new Color(.25f, .27f, .3f), h);
        Box("Rel Balkon", new Vector3(3.6f, .09f, .09f), new Vector3(w * .18f, 4.78f, d / 2 + 1.42f), new Color(.25f, .27f, .3f), h);
        // Garasi samping + pintu garasi bergaris
        Box("Garasi", new Vector3(4.4f, 3.1f, 6), new Vector3(w / 2 + 2.4f, 1.55f, .5f), Color.Lerp(wall, Color.gray, .18f), h);
        PitchedRoof("Atap Garasi", 5.2f, 1.2f, 6.8f, new Vector3(w / 2 + 2.4f, 3.1f, .5f), roof, h);
        Box("Pintu Garasi", new Vector3(3.6f, 2.5f, .14f), new Vector3(w / 2 + 2.4f, 1.25f, 3.56f), new Color(.78f, .8f, .84f), h);
        for (int i = 0; i < 4; i++)
            Box("Garis Garasi", new Vector3(3.6f, .07f, .05f), new Vector3(w / 2 + 2.4f, .55f + i * .6f, 3.65f), new Color(.55f, .58f, .62f), h);
        // AC outdoor + pipa
        Box("AC", new Vector3(1.1f, .85f, .45f), new Vector3(-w * .34f, 4.6f, d / 2 + .28f), new Color(.9f, .91f, .93f), h);
        Cyl("Kipas AC", new Vector3(.62f, .06f, .62f), new Vector3(-w * .34f, 4.6f, d / 2 + .52f), new Color(.5f, .53f, .57f), h)
            .transform.localRotation = Quaternion.Euler(90, 0, 0);
        // Halaman, pagar depan, semak bunga
        Box("Halaman", new Vector3(w + 7, .12f, 4.5f), new Vector3(1, .06f, d / 2 + 2.6f), new Color(.32f, .66f, .3f), h);
        for (int i = 0; i < 9; i++)
            Box("Pagar", new Vector3(.14f, 1.05f, .14f), new Vector3(-w / 2 - 2 + i * (w + 6) / 8f, .55f, d / 2 + 4.7f), Color.white, h);
        Box("Rel Pagar", new Vector3(w + 6.4f, .12f, .12f), new Vector3(1, 1.02f, d / 2 + 4.7f), Color.white, h);
        colliders.Add(new Bounds(new Vector3(cx, 0, cz), new Vector3(w + 9, 10, d + 9)));
    }
    // Menara kaca biru anime.
    void Tower(float cx, float cz)
    {
        float w = 13 + (float)rng.NextDouble() * 5, d = 13 + (float)rng.NextDouble() * 5;
        float hgt = 30 + (float)rng.NextDouble() * 30;
        var tints = new[] { new Color(.16f, .38f, .72f), new Color(.2f, .48f, .82f), new Color(.45f, .62f, .85f), new Color(.75f, .8f, .86f) };
        Color tint = tints[rng.Next(tints.Length)];
        var b = Box("Menara Kaca", new Vector3(w, hgt, d), new Vector3(cx, hgt / 2, cz), tint);
        b.GetComponent<Renderer>().material = FacadeMat(
            Color.Lerp(tint, Color.white, .25f), Color.Lerp(tint, Color.black, .35f),
            6, Mathf.RoundToInt(hgt / 3.2f), .1f);
        Box("Mahkota", new Vector3(w * .55f, 3.2f, d * .55f), new Vector3(cx, hgt + 1.6f, cz), Color.Lerp(tint, Color.white, .4f));
        Box("Lis Atap", new Vector3(w + .7f, .8f, d + .7f), new Vector3(cx, hgt + .4f, cz), new Color(.9f, .93f, .97f));
        Box("Lobi Kaca", new Vector3(w * .7f, 3.6f, 1.2f), new Vector3(cx, 1.8f, cz + d / 2 + .5f), new Color(.5f, .78f, .98f));
        Box("Kanopi Lobi", new Vector3(w * .8f, .3f, 2.6f), new Vector3(cx, 3.9f, cz + d / 2 + 1.2f), new Color(.25f, .3f, .4f));
        if (rng.NextDouble() < .6)
        {
            var pole = Cyl("Tiang Bendera", new Vector3(.09f, 3f, .09f), new Vector3(cx + w * .3f, hgt + 3.4f, cz), Color.white);
            var flag = Box("Bendera", new Vector3(2.2f, 1.2f, .06f), new Vector3(cx + w * .3f + 1.15f, hgt + 5.6f, cz),
                rng.NextDouble() < .5 ? new Color(.9f, .22f, .27f) : new Color(.15f, .5f, .9f));
            flags.Add(flag.transform);
        }
        colliders.Add(new Bounds(new Vector3(cx, 0, cz), new Vector3(w + 3, 10, d + 3)));
    }
    // Toko berawning + papan nama.
    void Shop(float cx, float cz, float rotY)
    {
        var s = new GameObject("Toko").transform;
        s.position = new Vector3(cx, 0, cz); s.rotation = Quaternion.Euler(0, rotY, 0);
        var cols = new[] { new Color(.98f, .75f, .35f), new Color(.45f, .75f, .95f), new Color(.95f, .55f, .6f), new Color(.55f, .85f, .6f) };
        Color c = cols[rng.Next(cols.Length)];
        var body = Box("Badan Toko", new Vector3(14, 8, 11), new Vector3(0, 4, 0), Color.Lerp(c, Color.white, .55f), s);
        body.GetComponent<Renderer>().material = FacadeMat(Color.Lerp(c, Color.white, .55f), new Color(.4f, .6f, .8f), 5, 2, .15f);
        Box("Papan Nama", new Vector3(11, 1.7f, .4f), new Vector3(0, 7.6f, 5.7f), c, s);
        for (int i = 0; i < 6; i++)
        {
            var awn = Box("Awning", new Vector3(2.1f, .12f, 2.4f), new Vector3(-5.25f + i * 2.1f, 3.6f, 6.4f),
                i % 2 == 0 ? c : Color.white, s);
            awn.transform.localRotation = Quaternion.Euler(22, 0, 0);
        }
        Prim(PrimitiveType.Cube, "Etalase", new Vector3(11.5f, 2.9f, .2f), new Vector3(0, 1.65f, 5.6f), GlassMat(), s);
        Box("Atap Toko", new Vector3(14.8f, .7f, 11.8f), new Vector3(0, 8.35f, 0), Color.Lerp(c, Color.black, .3f), s);
        colliders.Add(new Bounds(new Vector3(cx, 0, cz), new Vector3(17, 10, 14)));
    }

    void BuildCity()
    {
        Box("Tanah", new Vector3(City * 2 + 260, .1f, City * 2 + 340), new Vector3(0, -.08f, 40), new Color(.35f, .68f, .34f));
        var road = new Color(.16f, .17f, .2f); var line = Color.white;
        var walk = new Color(.82f, .83f, .85f);
        for (int i = -2; i <= 2; i++)
        {
            float p = i * Block;
            Box("Trotoar", new Vector3(City * 2, .1f, 20), new Vector3(0, .02f, p), walk);
            Box("Trotoar", new Vector3(20, .1f, City * 2), new Vector3(p, .02f, 0), walk);
            Box("Jalan", new Vector3(City * 2, .14f, 15), new Vector3(0, .05f, p), road);
            Box("Jalan", new Vector3(15, .14f, City * 2), new Vector3(p, .05f, 0), road);
            for (float s = -City; s < City; s += 9)
            {
                if (Mathf.Abs(((s % Block) + Block) % Block) < 11) continue;
                Box("Marka", new Vector3(2.2f, .16f, .38f), new Vector3(s, .07f, p), line);
                Box("Marka", new Vector3(.38f, .16f, 2.2f), new Vector3(p, .07f, s), line);
            }
            // Median semak hijau di boulevard tengah (segmen jauh dari titik mulai).
            if (i == 0)
                for (float s = 70; s < City - 6; s += 7)
                {
                    Bush(new Vector3(0, 0, s), 1.15f, s % 21 < 7);
                    Bush(new Vector3(0, 0, -s), 1.15f, s % 21 < 7);
                }
        }
        // Zebra cross di persimpangan tengah.
        for (int i = -3; i <= 3; i++)
        {
            Box("Zebra", new Vector3(1.1f, .17f, 5.5f), new Vector3(i * 2.1f, .08f, 11.5f), Color.white);
            Box("Zebra", new Vector3(5.5f, .17f, 1.1f), new Vector3(11.5f, .08f, i * 2.1f), Color.white);
        }
        // Blok kota: campuran menara kaca, rumah 3D, toko.
        for (int bx = -2; bx < 2; bx++) for (int bz = -2; bz < 2; bz++)
        {
            for (int i = 0; i < 4; i++)
            {
                float cx = (bx + .5f) * Block + (i % 2 == 1 ? 12.5f : -12.5f);
                float cz = (bz + .5f) * Block + (i < 2 ? -12.5f : 12.5f);
                if (Mathf.Abs(cx - (Block + 22)) < 26 && Mathf.Abs(cz - (-Block - 17)) < 26) continue; // area RS
                double roll = rng.NextDouble();
                float face = (i < 2) ? 180 : 0;
                if (roll < .42) Tower(cx, cz);
                else if (roll < .78) House(cx, cz, face);
                else Shop(cx, cz, face);
            }
            // Pohon + semak + lampu di sudut blok.
            Tree(new Vector3(bx * Block + Block - 11, 0, bz * Block + 11), 1f);
            Tree(new Vector3(bx * Block + 11, 0, bz * Block + Block - 11), .85f);
            Bush(new Vector3(bx * Block + Block - 11, 0, bz * Block + Block - 11), 1f, true);
            LampPost(new Vector3(bx * Block + 9.5f, 0, bz * Block + 9.5f), 45);
        }
        // Taman kecil + air mancur.
        var park = new Vector3(-Block - 27, 0, Block + 27);
        Cyl("Kolam", new Vector3(11, .5f, 11), park + Vector3.up * .25f, new Color(.75f, .78f, .82f));
        Cyl("Air Kolam", new Vector3(9.6f, .3f, 9.6f), park + Vector3.up * .55f, new Color(.3f, .65f, .95f));
        Cyl("Tiang Air Mancur", new Vector3(.7f, 1.6f, .7f), park + Vector3.up * 1.6f, new Color(.75f, .78f, .82f));
        fountain = Cyl("Semburan", new Vector3(2.6f, 1.7f, 2.6f), park + Vector3.up * 3.4f, new Color(.65f, .85f, 1f)).transform;
        Tree(park + new Vector3(-9, 0, -9), 1.15f); Tree(park + new Vector3(9, 0, 9), 1.05f);
        // Rumah sakit detail + helipad.
        var hosp = new GameObject("Rumah Sakit").transform;
        hosp.position = new Vector3(Block + 24, 0, -Block - 17);
        var hb = Box("RS", new Vector3(32, 17, 21), new Vector3(0, 8.5f, 0), Color.white, hosp);
        hb.GetComponent<Renderer>().material = FacadeMat(new Color(.96f, .97f, .99f), new Color(.45f, .7f, .92f), 8, 5, .2f);
        Box("RS Atap", new Vector3(34, 1.1f, 23), new Vector3(0, 17.5f, 0), new Color(.9f, .22f, .27f), hosp);
        Box("Plus V", new Vector3(2.2f, 7.5f, .3f), new Vector3(0, 12, 10.7f), new Color(.9f, .22f, .27f), hosp);
        Box("Plus H", new Vector3(7.5f, 2.2f, .3f), new Vector3(0, 12, 10.7f), new Color(.9f, .22f, .27f), hosp);
        Prim(PrimitiveType.Cube, "Lobi RS", new Vector3(13, 4, 1.4f), new Vector3(0, 2, 11.2f), GlassMat(), hosp);
        Box("Kanopi RS", new Vector3(16, .4f, 4.5f), new Vector3(0, 4.6f, 12.6f), new Color(.9f, .22f, .27f), hosp);
        Cyl("Helipad", new Vector3(13, .35f, 13), new Vector3(-9, 18.3f, 0), new Color(.3f, .33f, .38f), hosp);
        Box("H Kiri", new Vector3(.8f, .2f, 5), new Vector3(-10.6f, 18.55f, 0), Color.white, hosp);
        Box("H Kanan", new Vector3(.8f, .2f, 5), new Vector3(-7.4f, 18.55f, 0), Color.white, hosp);
        Box("H Tengah", new Vector3(3.2f, .2f, .8f), new Vector3(-9, 18.55f, 0), Color.white, hosp);
        colliders.Add(new Bounds(hosp.position, new Vector3(35, 10, 24)));
    }

    void BuildAmbulance()
    {
        // Ambulans chibi rounded: bodi putih, strip oranye-merah, salib besar,
        // jendela biru muda, papan salib bundar, lampu atap berkedip.
        amb = new GameObject("Ambulans").transform;
        amb.position = new Vector3(0, 0, 24);
        var orange = new Color(1f, .48f, .16f); var red = new Color(.92f, .2f, .24f);
        Box("Bodi", new Vector3(2.5f, 2.05f, 4.7f), new Vector3(0, 1.62f, -.55f), Color.white, amb);
        Sph("Atap Rounded", new Vector3(2.5f, .8f, 4.7f), new Vector3(0, 2.62f, -.55f), Color.white, amb);
        Box("Strip Oranye", new Vector3(2.56f, .62f, 4.76f), new Vector3(0, 1.12f, -.55f), orange, amb);
        Box("Strip Pink", new Vector3(2.56f, .4f, 4.76f), new Vector3(0, .62f, -.55f), new Color(1f, .72f, .72f), amb);
        Box("Kabin", new Vector3(2.35f, 1.5f, 1.7f), new Vector3(0, 1.28f, 2.55f), Color.white, amb);
        Sph("Kap Rounded", new Vector3(2.35f, 1f, 1.7f), new Vector3(0, 1.95f, 2.55f), Color.white, amb);
        var shield = Prim(PrimitiveType.Cube, "Kaca Depan", new Vector3(2f, 1.05f, .12f), new Vector3(0, 1.72f, 3.42f), GlassMat(), amb);
        shield.transform.localRotation = Quaternion.Euler(-12, 0, 0);
        Box("Strip Kabin", new Vector3(2.41f, .5f, 1.76f), new Vector3(0, .95f, 2.55f), orange, amb);
        Box("Grill", new Vector3(1.5f, .42f, .12f), new Vector3(0, .72f, 3.44f), new Color(.3f, .34f, .4f), amb);
        Box("Bemper", new Vector3(2.5f, .42f, .4f), new Vector3(0, .42f, 3.45f), new Color(.92f, .93f, .95f), amb);
        foreach (float x in new[] { -.82f, .82f })
        {
            Cyl("Lampu Depan", new Vector3(.42f, .1f, .42f), new Vector3(x, 1.08f, 3.44f), new Color(.65f, .85f, 1f), amb)
                .transform.localRotation = Quaternion.Euler(90, 0, 0);
            Box("Spion", new Vector3(.14f, .5f, .34f), new Vector3(x * 1.52f, 1.75f, 2.9f), red, amb);
        }
        foreach (float x in new[] { -1.28f, 1.28f })
        {
            // Salib besar di sisi bodi.
            Box("Salib V", new Vector3(.06f, 1.25f, .42f), new Vector3(x, 2.05f, -1.55f), red, amb);
            Box("Salib H", new Vector3(.06f, .42f, 1.25f), new Vector3(x, 2.05f, -1.55f), red, amb);
            Prim(PrimitiveType.Cube, "Jendela Sisi", new Vector3(.06f, .95f, 1.5f), new Vector3(x, 2.05f, .45f), GlassMat(), amb);
            Prim(PrimitiveType.Cube, "Jendela Kabin", new Vector3(.06f, .8f, 1.05f), new Vector3(x * .93f, 1.72f, 2.6f), GlassMat(), amb);
            // Lengkung roda pink.
            var arch = Prim(PrimitiveType.Cylinder, "Lengkung Roda", new Vector3(1.5f, .16f, 1.5f),
                new Vector3(x * .96f, .62f, 2.35f), Mat(new Color(1f, .72f, .72f)), amb);
            arch.transform.localRotation = Quaternion.Euler(0, 0, 90);
            var arch2 = Prim(PrimitiveType.Cylinder, "Lengkung Roda", new Vector3(1.5f, .16f, 1.5f),
                new Vector3(x * .96f, .62f, -1.85f), Mat(new Color(1f, .72f, .72f)), amb);
            arch2.transform.localRotation = Quaternion.Euler(0, 0, 90);
        }
        foreach (var p in new[] { new Vector2(-1.18f, 2.35f), new Vector2(1.18f, 2.35f), new Vector2(-1.18f, -1.85f), new Vector2(1.18f, -1.85f) })
        {
            var w = Cyl("Roda", new Vector3(1.16f, .22f, 1.16f), new Vector3(p.x, .58f, p.y), new Color(.1f, .1f, .12f), amb);
            w.transform.localRotation = Quaternion.Euler(0, 0, 90);
            var hub = Cyl("Velg", new Vector3(.55f, .24f, .55f), new Vector3(p.x, .58f, p.y), new Color(.85f, .87f, .9f), amb);
            hub.transform.localRotation = Quaternion.Euler(0, 0, 90);
        }
        // Papan salib bundar di atap + kotak AC + lampu bar.
        Cyl("Tiang Papan", new Vector3(.12f, .4f, .12f), new Vector3(0, 3.25f, .9f), Color.white, amb);
        var disc = Cyl("Papan Salib", new Vector3(1.05f, .14f, 1.05f), new Vector3(0, 3.75f, .9f), new Color(1f, .8f, .8f), amb);
        disc.transform.localRotation = Quaternion.Euler(90, 0, 0);
        Box("Salib Papan V", new Vector3(.3f, .78f, .1f), new Vector3(0, 3.75f, .98f), red, amb);
        Box("Salib Papan H", new Vector3(.78f, .3f, .1f), new Vector3(0, 3.75f, .98f), red, amb);
        Box("Kotak Atap", new Vector3(1.5f, .42f, 1.9f), new Vector3(0, 3.05f, -1.7f), Color.white, amb);
        barR = Box("Lampu Merah", new Vector3(.95f, .34f, .75f), new Vector3(-.6f, 2.95f, 1.75f), new Color(.4f, .07f, .07f), amb).GetComponent<Renderer>();
        barB = Box("Lampu Biru", new Vector3(.95f, .34f, .75f), new Vector3(.6f, 2.95f, 1.75f), new Color(.07f, .13f, .4f), amb).GetComponent<Renderer>();
        lightRed = MakeLight(new Color(1, .13f, .2f), new Vector3(-.75f, 3.4f, 1.75f));
        lightBlue = MakeLight(new Color(.13f, .4f, 1), new Vector3(.75f, 3.4f, 1.75f));
    }
    Light MakeLight(Color c, Vector3 pos)
    {
        var l = new GameObject("Lampu Sirene").AddComponent<Light>();
        l.transform.SetParent(amb, false); l.transform.localPosition = pos;
        l.type = LightType.Point; l.color = c; l.range = 28; l.intensity = 0; return l;
    }

    // Orang chibi: kepala besar, mata besar, senyum, lengan/kaki berayun.
    Transform ChibiPerson(Color shirt, Color pants, Color skin, bool police)
    {
        var root = new GameObject(police ? "Polisi" : "Pejalan Kaki").transform;
        var body = Cyl("Badan", new Vector3(.78f, .62f, .62f), new Vector3(0, 1.05f, 0), shirt, root);
        if (police)
        {
            Box("Rompi Neon", new Vector3(.86f, .72f, .7f), new Vector3(0, 1.12f, 0), new Color(.72f, .95f, .2f), root);
            Box("Strip Rompi", new Vector3(.88f, .16f, .72f), new Vector3(0, .95f, 0), new Color(.95f, .8f, .15f), root);
        }
        Sph("Kepala", Vector3.one * .95f, new Vector3(0, 1.95f, 0), skin, root);
        foreach (float x in new[] { -.17f, .17f })
        {
            Sph("Mata", Vector3.one * .15f, new Vector3(x, 2.02f, .44f), new Color(.08f, .08f, .1f), root);
            Sph("Kilau Mata", Vector3.one * .055f, new Vector3(x + .04f, 2.08f, .56f), Color.white, root);
            Sph("Pipi", new Vector3(.18f, .11f, .06f), new Vector3(x * 1.9f, 1.82f, .42f), new Color(1f, .68f, .62f), root);
        }
        var smile = Prim(PrimitiveType.Cylinder, "Senyum", new Vector3(.3f, .05f, .3f), new Vector3(0, 1.78f, .45f),
            Mat(new Color(.55f, .25f, .2f)), root);
        smile.transform.localRotation = Quaternion.Euler(90, 0, 0);
        if (police)
        {
            Cyl("Topi", new Vector3(1.02f, .34f, 1.02f), new Vector3(0, 2.42f, 0), new Color(.08f, .22f, .55f), root);
            Cyl("Lidah Topi", new Vector3(1.05f, .07f, .7f), new Vector3(0, 2.28f, .42f), new Color(.05f, .12f, .3f), root);
            Box("Lencana", new Vector3(.3f, .36f, .08f), new Vector3(0, 2.46f, .52f), new Color(.98f, .8f, .2f), root);
            Box("Sabuk", new Vector3(.84f, .18f, .68f), new Vector3(0, .68f, 0), new Color(.12f, .12f, .14f), root);
        }
        else
        {
            Sph("Rambut", new Vector3(.98f, .62f, .98f), new Vector3(0, 2.22f, -.06f),
                new[] { new Color(.25f, .15f, .1f), new Color(.1f, .1f, .12f), new Color(.55f, .35f, .18f) }[rng.Next(3)], root);
        }
        Transform Limb(string n, Vector3 pivot, Color c, float len)
        {
            var p = new GameObject(n).transform;
            p.SetParent(root, false); p.localPosition = pivot;
            Cyl(n, new Vector3(.2f, len / 2, .2f), new Vector3(0, -len / 2, 0), c, p);
            Sph("Ujung", Vector3.one * .24f, new Vector3(0, -len, 0), skin, p);
            return p;
        }
        var armL = Limb("LenganKiri", new Vector3(-.48f, 1.38f, 0), shirt, .68f);
        var armR = Limb("LenganKanan", new Vector3(.48f, 1.38f, 0), shirt, .68f);
        var legL = Limb("KakiKiri", new Vector3(-.2f, .62f, 0), pants, .58f);
        var legR = Limb("KakiKanan", new Vector3(.2f, .62f, 0), pants, .58f);
        root.name += "|" + armL.GetInstanceID(); // penanda unik, tidak dipakai gameplay
        peds.Add(new Pedestrian { root = root, armL = armL, armR = armR, legL = legL, legR = legR });
        return root;
    }

    void BuildPeople()
    {
        var shirts = new[] { new Color(.95f, .45f, .4f), new Color(.3f, .65f, .95f), new Color(.45f, .85f, .5f),
            new Color(.98f, .8f, .3f), new Color(.75f, .55f, .95f), new Color(.98f, .6f, .8f) };
        var skins = new[] { new Color(.98f, .8f, .64f), new Color(.9f, .68f, .5f), new Color(.72f, .5f, .36f) };
        for (int i = 0; i < 14; i++)
        {
            var root = ChibiPerson(shirts[i % shirts.Length], new Color(.25f, .32f, .5f), skins[i % skins.Length], false);
            var ped = peds[peds.Count - 1];
            float road = (i % 5 - 2) * Block;
            float side = (i % 2 == 0 ? 9.6f : -9.6f);
            if (i % 3 == 0) { ped.a = new Vector3(road + side, 0, -City + 18); ped.b = new Vector3(road + side, 0, City - 18); }
            else { ped.a = new Vector3(-City + 18, 0, road + side); ped.b = new Vector3(City - 18, 0, road + side); }
            ped.t = (float)rng.NextDouble(); ped.speed = .008f + (float)rng.NextDouble() * .006f;
            ped.phase = (float)rng.NextDouble() * 6.28f;
            root.position = Vector3.Lerp(ped.a, ped.b, ped.t);
        }
        // Polisi lalu lintas di podium persimpangan + lampu lalu lintas berfungsi.
        var podium = Cyl("Podium", new Vector3(2.6f, .55f, 2.6f), new Vector3(10.5f, .55f, 10.5f), new Color(.9f, .25f, .25f));
        Cyl("Podium Putih", new Vector3(2.65f, .18f, 2.65f), new Vector3(10.5f, .85f, 10.5f), Color.white);
        var police = ChibiPerson(new Color(.1f, .3f, .7f), new Color(.1f, .25f, .6f), new Color(.98f, .8f, .64f), true);
        police.position = new Vector3(10.5f, 1.05f, 10.5f);
        police.rotation = Quaternion.Euler(0, -45, 0);
        var pp = peds[peds.Count - 1];
        pp.a = pp.b = police.position; pp.speed = 0;
        policeArm = pp.armR;
        BuildTrafficLight(new Vector3(10.5f, 0, -10.5f), 180);
        BuildTrafficLight(new Vector3(-10.5f, 0, 10.5f), 0);
        // Kucing kuning kecil menyeberang zebra cross.
        cat = new GameObject("Kucing").transform;
        var yellow = new Color(1f, .78f, .25f);
        Sph("Badan Kucing", new Vector3(.55f, .5f, .95f), new Vector3(0, .48f, 0), yellow, cat);
        Sph("Kepala Kucing", Vector3.one * .55f, new Vector3(0, .72f, .55f), yellow, cat);
        foreach (float x in new[] { -.16f, .16f })
        {
            var ear = Prim(PrimitiveType.Cylinder, "Telinga", new Vector3(.16f, .22f, .16f), new Vector3(x, 1.05f, .5f), Mat(yellow), cat);
            Sph("Mata Kucing", Vector3.one * .08f, new Vector3(x * .7f, .78f, .82f), new Color(.1f, .1f, .1f), cat);
            Cyl("Kaki Kucing", new Vector3(.13f, .26f, .13f), new Vector3(x, .22f, .3f), yellow, cat);
            Cyl("Kaki Kucing", new Vector3(.13f, .26f, .13f), new Vector3(x, .22f, -.32f), yellow, cat);
        }
        var tail = Cyl("Ekor", new Vector3(.1f, .45f, .1f), new Vector3(0, .85f, -.62f), yellow, cat);
        tail.transform.localRotation = Quaternion.Euler(-38, 0, 0);
    }
    readonly List<Renderer[]> trafficLights = new List<Renderer[]>();
    void BuildTrafficLight(Vector3 pos, float rotY)
    {
        var tl = new GameObject("Lampu Lalu Lintas").transform;
        tl.position = pos; tl.rotation = Quaternion.Euler(0, rotY, 0);
        Cyl("Tiang", new Vector3(.18f, 2.6f, .18f), new Vector3(0, 2.6f, 0), new Color(.18f, .2f, .24f), tl);
        Box("Kotak Lampu", new Vector3(1.05f, 2.9f, .8f), new Vector3(0, 6.2f, 0), new Color(.16f, .18f, .22f), tl);
        var lamps = new Renderer[3];
        var cols = new[] { new Color(1, .22f, .22f), new Color(1, .78f, .15f), new Color(.2f, .9f, .35f) };
        for (int i = 0; i < 3; i++)
        {
            var lamp = Cyl("Lampu", new Vector3(.68f, .12f, .68f), new Vector3(0, 7.15f - i * .95f, .44f), cols[i], tl);
            lamp.transform.localRotation = Quaternion.Euler(90, 0, 0);
            lamps[i] = lamp.GetComponent<Renderer>();
            lamps[i].material = new Material(Shader.Find("Standard")) { color = cols[i] };
        }
        trafficLights.Add(lamps);
    }

    void BuildTraffic()
    {
        var cols = new[] { new Color(.92f, .18f, .18f), new Color(.2f, .5f, .95f), new Color(.98f, .98f, .98f),
            new Color(.98f, .75f, .2f), new Color(.35f, .8f, .45f), new Color(.95f, .5f, .15f) };
        for (int i = 0; i < 9; i++)
        {
            var car = new GameObject("Mobil Lalu Lintas").transform;
            Color c = cols[i % cols.Length];
            int kind = i % 3; // 0 hatch bemper kuning, 1 sport rendah, 2 pikap bak terbuka
            if (kind == 0)
            {
                Box("Bodi", new Vector3(2.1f, 1.05f, 3.9f), new Vector3(0, .85f, 0), c, car);
                Sph("Atap", new Vector3(1.95f, .95f, 2.3f), new Vector3(0, 1.55f, -.25f), c, car);
                Prim(PrimitiveType.Cube, "Kaca", new Vector3(1.75f, .72f, 2.05f), new Vector3(0, 1.5f, -.22f), GlassMat(), car);
                Box("Bemper Kuning", new Vector3(2.25f, .55f, .5f), new Vector3(0, .5f, 2.05f), new Color(1f, .82f, .15f), car);
                Box("Grill Hijau", new Vector3(1.05f, .62f, .14f), new Vector3(0, .92f, 1.98f), new Color(.25f, .72f, .35f), car);
            }
            else if (kind == 1)
            {
                Box("Bodi Sport", new Vector3(2.15f, .68f, 4.6f), new Vector3(0, .62f, 0), c, car);
                Sph("Kabin Sport", new Vector3(1.85f, .72f, 2.2f), new Vector3(0, 1.08f, -.3f), c, car);
                Prim(PrimitiveType.Cube, "Kaca Sport", new Vector3(1.65f, .55f, 1.95f), new Vector3(0, 1.05f, -.28f), GlassMat(), car);
                Box("Spoiler", new Vector3(2.1f, .14f, .55f), new Vector3(0, 1.12f, -2.25f), new Color(.15f, .15f, .18f), car);
            }
            else
            {
                Box("Kabin Pikap", new Vector3(2.15f, 1.5f, 2.1f), new Vector3(0, 1.2f, 1.15f), c, car);
                Prim(PrimitiveType.Cube, "Kaca Pikap", new Vector3(1.85f, .85f, .14f), new Vector3(0, 1.55f, 2.22f), GlassMat(), car);
                Box("Bak", new Vector3(2.15f, .95f, 2.5f), new Vector3(0, .95f, -1.15f), c, car);
                Box("Lantai Bak", new Vector3(1.85f, .16f, 2.2f), new Vector3(0, 1.45f, -1.15f), new Color(.62f, .68f, .74f), car);
                Box("Bemper Putih", new Vector3(2.3f, .4f, .4f), new Vector3(0, .45f, 2.3f), Color.white, car);
            }
            foreach (var p in new[] { new Vector2(-1.02f, 1.45f), new Vector2(1.02f, 1.45f), new Vector2(-1.02f, -1.45f), new Vector2(1.02f, -1.45f) })
            {
                var w = Cyl("Roda", new Vector3(.92f, .2f, .92f), new Vector3(p.x, .46f, p.y), new Color(.1f, .1f, .12f), car);
                w.transform.localRotation = Quaternion.Euler(0, 0, 90);
                var hub = Cyl("Velg", new Vector3(.48f, .22f, .48f), new Vector3(p.x, .46f, p.y), new Color(.88f, .9f, .93f), car);
                hub.transform.localRotation = Quaternion.Euler(0, 0, 90);
            }
            foreach (float x in new[] { -.68f, .68f })
                Sph("Lampu Mobil", new Vector3(.42f, .34f, .16f), new Vector3(x, .92f, 2.02f), new Color(1f, .95f, .75f), car);
            float road = (i % 5 - 2) * Block;
            bool vertical = i % 2 == 0;
            float lane = (i % 4 < 2) ? 3.6f : -3.6f;
            Vector3 dir = vertical ? new Vector3(0, 0, lane > 0 ? 1 : -1) : new Vector3(lane > 0 ? -1 : 1, 0, 0);
            float along = -City + (i * 41) % (City * 2);
            car.position = vertical ? new Vector3(road + lane, 0, along) : new Vector3(along, 0, road + lane);
            car.rotation = Quaternion.LookRotation(dir);
            traffic.Add(new TrafficCar { root = car, dir = dir, speed = 9 + (i % 4) * 2.2f });
        }
    }

    void BuildMarker()
    {
        marker = new GameObject("Penanda").transform;
        var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        beam.transform.SetParent(marker, false);
        beam.transform.localPosition = new Vector3(0, 14, 0);
        beam.transform.localScale = new Vector3(5.4f, 14, 5.4f);
        var m = new Material(Shader.Find("Standard")) { color = new Color(1, .82f, .4f, .28f) };
        m.SetFloat("_Mode", 3); m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetInt("_ZWrite", 0); m.EnableKeyword("_ALPHABLEND_ON"); m.renderQueue = 3000;
        beam.GetComponent<Renderer>().material = m;
        Destroy(beam.GetComponent<Collider>());
        var ring = Cyl("Cincin Tujuan", new Vector3(8.5f, .16f, 8.5f), new Vector3(0, .12f, 0), new Color(1f, .78f, .2f), marker);
        // Pasien chibi menunggu.
        patient = new GameObject("Pasien").transform;
        Cyl("Badan Pasien", new Vector3(.8f, .62f, .64f), new Vector3(0, 1.05f, 0), new Color(.16f, .62f, .56f), patient);
        Sph("Kepala Pasien", Vector3.one * .95f, new Vector3(0, 1.95f, 0), new Color(.98f, .8f, .64f), patient);
        foreach (float x in new[] { -.17f, .17f })
            Sph("Mata Pasien", Vector3.one * .15f, new Vector3(x, 2.02f, .44f), new Color(.08f, .08f, .1f), patient);
        Box("Perban", new Vector3(1f, .3f, 1f), new Vector3(0, 2.32f, 0), Color.white, patient);
        Box("Plus Perban V", new Vector3(.16f, .34f, .05f), new Vector3(0, 2.32f, .51f), new Color(.92f, .2f, .24f), patient);
        Box("Plus Perban H", new Vector3(.42f, .14f, .05f), new Vector3(0, 2.32f, .51f), new Color(.92f, .2f, .24f), patient);
    }

    void Show(string t) { message = t; messageUntil = Time.time + 2.6f; }
    Vector3 RoadPoint()
    {
        float lane = Random.Range(-2, 3) * Block, along = Random.Range(-City * .85f, City * .85f);
        return Random.value < .5f ? new Vector3(lane, 0, along) : new Vector3(along, 0, lane);
    }
    void NewMission()
    {
        antar = false; target = RoadPoint();
        if (Vector3.Distance(target, amb.position) < 45) target.x *= -1;
        patient.position = target; patient.gameObject.SetActive(true); marker.position = target;
    }
    void StartGame()
    {
        score = 0; saved = 0; timeLeft = 150; speed = 0; heading = Mathf.PI;
        amb.position = new Vector3(0, 0, 24); playing = true;
        if (!siren) ToggleSiren();
        NewMission(); Show("Berangkat! Jemput pasien pertama");
    }
    void ToggleSiren()
    {
        siren = !siren;
        if (siren) sirenAudio.Play(); else sirenAudio.Stop();
    }

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, .05f);
        if (Input.GetKeyDown(KeyCode.L)) ToggleSiren();
        if (Input.GetKeyDown(KeyCode.C)) camMode = (camMode + 1) % 2;
        // Animasi kota.
        foreach (var c in clouds) { c.position += Vector3.right * dt * 1.6f; if (c.position.x > 380) c.position = new Vector3(-380, c.position.y, c.position.z); }
        for (int i = 0; i < flags.Count; i++)
            flags[i].localRotation = Quaternion.Euler(0, Mathf.Sin(Time.time * 3.2f + i) * 16, Mathf.Sin(Time.time * 4.1f + i) * 5);
        if (fountain != null)
        {
            float s = 1f + Mathf.Sin(Time.time * 5f) * .14f;
            fountain.localScale = new Vector3(2.6f * s, 3.4f * (2 - s) * .5f + 1.2f, 2.6f * s);
        }
        float cycle = Time.time % 12f;
        int phase = cycle < 5 ? 2 : cycle < 6.5f ? 1 : 0; // hijau, kuning, merah
        var lampCols = new[] { new Color(1, .22f, .22f), new Color(1, .78f, .15f), new Color(.2f, .9f, .35f) };
        foreach (var lamps in trafficLights)
            for (int i = 0; i < 3; i++)
                lamps[i].material.color = i == phase ? lampCols[i] : Color.Lerp(lampCols[i], Color.black, .72f);
        if (policeArm != null) policeArm.localRotation = Quaternion.Euler(0, 0, -125 + Mathf.Sin(Time.time * 2.6f) * 28);
        // Kucing menyeberang bolak-balik zebra cross.
        if (cat != null)
        {
            float t = Mathf.PingPong(Time.time * .055f, 1f);
            cat.position = new Vector3(Mathf.Lerp(-8.5f, 8.5f, t), Mathf.Abs(Mathf.Sin(Time.time * 7f)) * .07f, 11.5f);
            cat.rotation = Quaternion.Euler(0, Mathf.Cos(Time.time * .055f * Mathf.PI) > 0 ? 90 : -90, 0);
        }
        // Pejalan kaki berjalan, menepi saat ambulans dekat.
        foreach (var ped in peds)
        {
            if (ped.speed <= 0) continue;
            ped.t += ped.speed * dt * (playing ? 1 : .7f);
            if (ped.t > 1) { ped.t = 0; var tmp = ped.a; ped.a = ped.b; ped.b = tmp; }
            Vector3 pos = Vector3.Lerp(ped.a, ped.b, ped.t);
            Vector3 away = pos - amb.position; away.y = 0;
            if (away.magnitude < 7 && away.magnitude > .01f) pos += away.normalized * (7 - away.magnitude) * .55f;
            float bob = Mathf.Abs(Mathf.Sin(Time.time * 6.5f + ped.phase)) * .09f;
            ped.root.position = pos + Vector3.up * bob;
            Vector3 dir = (ped.b - ped.a).normalized;
            if (dir.sqrMagnitude > .01f) ped.root.rotation = Quaternion.LookRotation(dir);
            float swing = Mathf.Sin(Time.time * 6.5f + ped.phase) * 34;
            ped.armL.localRotation = Quaternion.Euler(swing, 0, 6);
            ped.armR.localRotation = Quaternion.Euler(-swing, 0, -6);
            ped.legL.localRotation = Quaternion.Euler(-swing, 0, 0);
            ped.legR.localRotation = Quaternion.Euler(swing, 0, 0);
        }
        // Lalu lintas, melambat/menepi dekat ambulans bersirene.
        foreach (var car in traffic)
        {
            Vector3 toAmb = amb.position - car.root.position;
            float dist = toAmb.magnitude;
            float v = car.speed * (siren && dist < 26 ? .35f : 1f);
            car.root.position += car.dir * v * dt;
            if (siren && dist < 20)
            {
                Vector3 side = Vector3.Cross(Vector3.up, car.dir);
                car.root.position += side * dt * 1.4f * (Vector3.Dot(side, toAmb) > 0 ? -1 : 1);
            }
            if (Mathf.Abs(car.root.position.x) > City + 14 || Mathf.Abs(car.root.position.z) > City + 14)
                car.root.position = -car.dir * (City + 8) + new Vector3(
                    Mathf.Abs(car.dir.z) > .5f ? car.root.position.x : 0, 0,
                    Mathf.Abs(car.dir.x) > .5f ? car.root.position.z : 0);
        }

        if (playing)
        {
            bool up = Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) || Time.time < touchGasUntil;
            bool down = Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) || Time.time < touchBrakeUntil;
            float steerIn = ((Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) || Time.time < touchLeftUntil) ? 1 : 0)
                          - ((Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) || Time.time < touchRightUntil) ? 1 : 0);
            if (up) speed += 26 * dt;
            if (down) speed -= (speed > 1 ? 34 : 14) * dt;
            if (Input.GetKey(KeyCode.Space)) speed -= speed * 3.2f * dt;
            speed -= speed * .55f * dt; speed = Mathf.Clamp(speed, -13, 38);
            if (!up && !down && Mathf.Abs(speed) < .25f) speed = 0;
            steer = Mathf.Lerp(steer, steerIn, Mathf.Min(1, dt * 7));
            heading += steer * dt * 1.55f * Mathf.Min(1, Mathf.Abs(speed) / 9) * (speed < 0 ? -1 : 1);
            if (Input.GetKeyDown(KeyCode.R)) { amb.position = new Vector3(Mathf.Round(amb.position.x / Block) * Block, 0, amb.position.z); speed = 0; }
            var next = amb.position + new Vector3(Mathf.Sin(heading), 0, Mathf.Cos(heading)) * speed * dt;
            bool hit = false;
            foreach (var c in colliders) if (c.Contains(new Vector3(next.x, 0, next.z))) { hit = true; break; }
            if (hit) { if (Mathf.Abs(speed) > 9) { score = Mathf.Max(0, score - 25); Show("Menabrak! Skor -25"); } speed *= -.28f; }
            else amb.position = new Vector3(Mathf.Clamp(next.x, -City, City), 0, Mathf.Clamp(next.z, -City, City));
            amb.rotation = Quaternion.Euler(0, heading * Mathf.Rad2Deg, -steer * Mathf.Min(1, Mathf.Abs(speed) / 38) * 3);
            amb.position += Vector3.up * (Mathf.Abs(speed) > 2 ? Mathf.Abs(Mathf.Sin(Time.time * 14)) * .025f : 0);
            timeLeft -= dt;
            if (timeLeft <= 0) { timeLeft = 0; playing = false; if (siren) ToggleSiren(); }
            float dist = Vector3.Distance(amb.position, target);
            if (dist < 5.6f && Mathf.Abs(speed) < 7)
            {
                if (!antar)
                {
                    antar = true; target = Hospital; patient.gameObject.SetActive(false);
                    marker.position = target; score += 100; Show("Pasien naik! Antar ke rumah sakit");
                }
                else
                {
                    saved++; int bonus = Mathf.RoundToInt(timeLeft);
                    score += 300 + bonus; timeLeft += 45;
                    Show("Pasien selamat! +" + (300 + bonus) + " skor, +45 detik"); NewMission();
                }
            }
        }
        flash += dt * (siren ? 7 : 0);
        bool on = siren && Mathf.Sin(flash) > 0;
        lightRed.intensity = on ? 2.6f : 0; lightBlue.intensity = siren && !on ? 2.6f : 0;
        barR.material.color = on ? new Color(1, .2f, .27f) : new Color(.4f, .07f, .07f);
        barB.material.color = siren && !on ? new Color(.2f, .53f, 1) : new Color(.07f, .13f, .4f);
        patient.Rotate(0, 80 * dt, 0);
        float back = camMode == 1 ? 27 : 15.5f, up2 = camMode == 1 ? 18 : 7f;
        var desired = amb.position + new Vector3(-Mathf.Sin(heading) * back, up2, -Mathf.Cos(heading) * back);
        cam.position = Vector3.Lerp(cam.position, desired, Mathf.Min(1, dt * 4.2f));
        cam.LookAt(amb.position + new Vector3(Mathf.Sin(heading) * 7, 2.2f, Mathf.Cos(heading) * 7));
    }

    void OnGUI()
    {
        float u = Mathf.Clamp(Screen.height / 800f, .75f, 1.6f);
        var big = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(24 * u), fontStyle = FontStyle.Bold };
        var mid = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(17 * u) };
        big.normal.textColor = Color.white; mid.normal.textColor = Color.white;
        GUI.Box(new Rect(12, 12, 330 * u, 104 * u), "");
        GUI.Label(new Rect(24, 18, 310 * u, 32 * u), "AMBULANCE SIMULATOR", big);
        float dist = Vector3.Distance(amb.position, target);
        GUI.Label(new Rect(24, 52 * u, 310 * u, 26 * u), playing
            ? (antar ? "Antar ke rumah sakit — " : "Jemput pasien — ") + Mathf.RoundToInt(dist) + " m"
            : "Tekan Mulai untuk bertugas", mid);
        GUI.Label(new Rect(24, 80 * u, 310 * u, 26 * u),
            "Waktu " + Mathf.FloorToInt(timeLeft / 60) + ":" + Mathf.FloorToInt(timeLeft % 60).ToString("00")
            + "   Skor " + score + "   Pasien " + saved, mid);
        // Panah penunjuk arah tujuan.
        if (playing)
        {
            Vector3 to = target - amb.position;
            float ang = Mathf.Atan2(to.x, to.z) - heading;
            var pivot = new Vector2(Screen.width / 2, 64 * u);
            GUIUtility.RotateAroundPivot(ang * Mathf.Rad2Deg, pivot);
            GUI.Label(new Rect(pivot.x - 20, pivot.y - 26 * u, 40, 44 * u), "^",
                new GUIStyle(big) { fontSize = Mathf.RoundToInt(40 * u), alignment = TextAnchor.MiddleCenter });
            GUI.matrix = Matrix4x4.identity;
        }
        GUI.Label(new Rect(Screen.width - 170 * u, Screen.height - 64 * u, 160 * u, 44 * u),
            Mathf.RoundToInt(Mathf.Abs(speed) * 3.6f) + " km/jam", big);
        if (Time.time < messageUntil)
            GUI.Label(new Rect(Screen.width / 2 - 260, Screen.height * .15f, 520, 38 * u), message,
                new GUIStyle(big) { alignment = TextAnchor.MiddleCenter });
        if (playing)
        {
            float bw = 92 * u, bh = 92 * u, y = Screen.height - bh - 18;
            var btn = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(30 * u), fontStyle = FontStyle.Bold };
            if (GUI.RepeatButton(new Rect(18, y, bw, bh), "<", btn)) touchLeftUntil = Time.time + .18f;
            if (GUI.RepeatButton(new Rect(26 + bw, y, bw, bh), ">", btn)) touchRightUntil = Time.time + .18f;
            if (GUI.RepeatButton(new Rect(Screen.width - 2 * bw - 26, y - bh - 70 * u, bw, bh), "GAS", btn)) touchGasUntil = Time.time + .18f;
            if (GUI.RepeatButton(new Rect(Screen.width - bw - 18, y - bh - 70 * u, bw, bh), "REM", btn)) touchBrakeUntil = Time.time + .18f;
            var small = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(16 * u), fontStyle = FontStyle.Bold };
            if (GUI.Button(new Rect(Screen.width - 210 * u, 14, 96 * u, 46 * u), siren ? "Sirene ON" : "Sirene", small)) ToggleSiren();
            if (GUI.Button(new Rect(Screen.width - 106 * u, 14, 96 * u, 46 * u), "Kamera", small)) camMode = (camMode + 1) % 2;
        }
        if (!playing)
        {
            float w = Mathf.Min(560, Screen.width - 40), h = 330 * u;
            GUI.Box(new Rect(Screen.width / 2 - w / 2, Screen.height / 2 - h / 2, w, h), "");
            GUI.Label(new Rect(Screen.width / 2 - w / 2 + 20, Screen.height / 2 - h / 2 + 24 * u, w - 40, 44 * u),
                "AMBULANCE SIMULATOR", new GUIStyle(big) { fontSize = Mathf.RoundToInt(32 * u), alignment = TextAnchor.MiddleCenter });
            GUI.Label(new Rect(Screen.width / 2 - w / 2 + 30, Screen.height / 2 - h / 2 + 86 * u, w - 60, 110 * u),
                saved > 0 || score > 0
                    ? "Waktu habis! Pasien selamat: " + saved + " — Skor akhir: " + score
                    : "Jemput pasien di titik kuning, antar ke rumah sakit sebelum waktu habis.\nWASD/panah atau tombol sentuh, L sirene, C kamera, R reset.",
                new GUIStyle(mid) { alignment = TextAnchor.MiddleCenter, wordWrap = true });
            if (GUI.Button(new Rect(Screen.width / 2 - 120 * u, Screen.height / 2 + 62 * u, 240 * u, 58 * u),
                    score > 0 ? "Main Lagi" : "Mulai Bertugas",
                    new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(22 * u), fontStyle = FontStyle.Bold })) StartGame();
        }
    }
}
