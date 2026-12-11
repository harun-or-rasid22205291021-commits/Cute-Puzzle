// Cute Maze Puzzle - reach the green goal, dodge spinners, neon lights and spikes.
// One file. Press Play in any scene: it builds the levels, art, UI and sounds itself.
// Move: Arrow keys / WASD (or a gamepad stick).
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class CutePuzzleGame : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (FindAnyObjectByType<CutePuzzleGame>() != null) return;
        new GameObject("CutePuzzleGame").AddComponent<CutePuzzleGame>();
    }

    // ---------------- levels ----------------
    // # wall  . floor  S start  G goal  * collectible star  ^ spike  R red spinner  H neon moving left-right  V neon moving up-down
    class LevelDef { public string name; public float time; public string floorA, floorB, wall, bg, bgTop; public int theme; public string[] map; }
    static readonly LevelDef[] Levels =
    {
        new LevelDef { name = "Candy Hall", time = 60, floorA = "#FFF4F8", floorB = "#FFE4EF", wall = "#C9B5FB", bg = "#F7C9DD", bgTop = "#FFF0F6", theme = 0, map = new[] {
            "##################",
            "#S..#....*..#....#",
            "#...#..^^^..#....#",
            "#...#.......#..G.#",
            "#...#...#...#....#",
            "#.......#...##.###",
            "#.......#........#",
            "####.####..R.....#",
            "#.......H......*.#",
            "#..^^.*.#........#",
            "##################" } },
        new LevelDef { name = "Neon Garden", time = 60, floorA = "#F1FFF8", floorB = "#DDF6EA", wall = "#8ED8BE", bg = "#BFE8D8", bgTop = "#F0FFF8", theme = 1, map = new[] {
            "##################",
            "#S.....#....*....#",
            "#......H..R...^^.#",
            "#......#.........#",
            "###V####.....#####",
            "#.....^#.....#...#",
            "#..R...#.....#.G.#",
            "#......#.....H...#",
            "#.^^...H.........#",
            "#*.....#.....#.*.#",
            "##################" } },
        new LevelDef { name = "Star Castle", time = 75, floorA = "#F6F1FF", floorB = "#E6DCFF", wall = "#A996EE", bg = "#C9B8F2", bgTop = "#F3EEFF", theme = 2, map = new[] {
            "##################",
            "#S..^..#........*#",
            "#......H...R.....#",
            "#..R...#..^^^.#V##",
            "####.###.*....#..#",
            "#...........R.#..#",
            "#.^^^.........H.G#",
            "#.....##V######..#",
            "#..R..#..........#",
            "#*....H....^^^...#",
            "##################" } },
    };

    // ---------------- runtime data ----------------
    class Spinner { public Transform t; public Vector2 c; public float ang, speed; }
    class Mover { public Transform t; public Vector2 a, b; public bool vertical; public float speed, phase; public Vector2 pos; }
    class Spike { public Transform up; public SpriteRenderer upSr; public Vector2 c; public float offset, amount; }
    class Bit { public Transform t; public SpriteRenderer sr; public Vector2 v; public float life, max, spin, size, grav = 6; }
    class Pickup { public Transform t; public Vector2 c; public float phase; }
    class Cloud { public Transform t; public float speed; }

    enum State { Title, Playing, Dead, Clear, Won }
    State state = State.Title;
    int level, deaths;
    float timeLeft, stateTimer, totalTime, invuln, msgTimer;
    string msg = "";
    Vector2 playerPos, vel, startPos, goalPos;
    const float R = 0.3f, Speed = 4.2f;
    int W, H; bool[,] wall;

    readonly List<Spinner> spinners = new List<Spinner>();
    readonly List<Mover> movers = new List<Mover>();
    readonly List<Spike> spikes = new List<Spike>();
    readonly List<Bit> bits = new List<Bit>();
    readonly List<Pickup> pickups = new List<Pickup>();
    readonly List<Cloud> clouds = new List<Cloud>();
    readonly List<Transform> spikePads = new List<Transform>();
    int got, gotTotal; float shake, introTimer, blinkTimer = 2, trailTimer, antAng, antVel;
    bool muted; AudioSource music; AudioClip aDing;
    Transform antenna, bgQuad, goalRing; SpriteRenderer eyesSr;
    Sprite sTile, sBoard, sGrad, sCloud, sAntenna, sEyesClosed, sPickup, sRing, sFlower, sSprinkle, sTinyStar, sLolli;
    Transform levelRoot, player, body, eyes, goal, pShadow;
    Camera cam; Material mat;
    Sprite sSquare, sWall, sShadow, sBody, sEyes, sBar, sHub, sNeon, sSpikeUp, sSpikePad, sGoal, sHeart, sDot;
    Texture2D roundTex, starTex; GUIStyle roundStyle, textStyle;
    AudioSource au; AudioClip aStart, aOops, aClear, aWin;
    System.Random rng = new System.Random();

    static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }

    // ---------------- setup ----------------
    void Start()
    {
        Application.targetFrameRate = 60;
        cam = Camera.main;
        if (cam == null) { cam = new GameObject("Main Camera").AddComponent<Camera>(); cam.tag = "MainCamera"; }
        cam.orthographic = true; cam.clearFlags = CameraClearFlags.SolidColor;

        var sh = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        if (sh != null) mat = new Material(sh);

        MakeArt();
        if (FindAnyObjectByType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();
        au = gameObject.AddComponent<AudioSource>();
        aStart = Tone(0.25f, t => Mathf.Sin(2 * Mathf.PI * (520 + 900 * t) * t) * Mathf.Exp(-t * 12));
        aOops = Tone(0.4f, t => Mathf.Sin(2 * Mathf.PI * (620 - 700 * t) * t) * Mathf.Exp(-t * 6) * 0.8f);
        aClear = Tone(0.7f, t => Note(t, new[] { 659.3f, 784f, 1046.5f }, 0.12f));
        aWin = Tone(1.3f, t => Note(t, new[] { 523.3f, 659.3f, 784f, 1046.5f, 1318.5f }, 0.14f));
        aDing = Tone(0.35f, t => (Mathf.Sin(2 * Mathf.PI * 1568f * t) + 0.5f * Mathf.Sin(2 * Mathf.PI * 2093f * t)) * Mathf.Exp(-t * 10) * 0.6f);
        music = gameObject.AddComponent<AudioSource>();
        music.clip = MakeMusic(); music.loop = true; music.volume = 0.22f; music.Play();

        level = 0; BuildLevel();
        state = State.Title;
    }

    static float Note(float t, float[] f, float step)
    {
        int i = Mathf.Min(f.Length - 1, (int)(t / step)); float lt = t - i * step;
        return Mathf.Sin(2 * Mathf.PI * f[i] * t) * Mathf.Exp(-lt * (i == f.Length - 1 ? 4 : 12)) * 0.6f;
    }
    AudioClip Tone(float len, System.Func<float, float> f)
    {
        int sr = 44100, n = (int)(sr * len); var d = new float[n];
        for (int i = 0; i < n; i++) d[i] = f(i / (float)sr) * 0.45f;
        var c = AudioClip.Create("tone", n, 1, sr, false); c.SetData(d, 0); return c;
    }
    void Play(AudioClip c) { if (au && c) au.PlayOneShot(c); }

    // a little music-box loop: C major pentatonic melody over a soft bass, 8 bars
    AudioClip MakeMusic()
    {
        int sr = 44100; float beat = 0.3f; int beats = 32; int n = (int)(sr * beat * beats);
        float[] scale = { 523.3f, 587.3f, 659.3f, 784f, 880f, 1046.5f };
        int[] mel = { 0, 2, 4, 2, 3, -1, 2, -1, 1, 2, 3, 5, 4, -1, 2, -1, 0, 2, 4, 5, 4, 3, 2, -1, 1, 3, 2, 1, 0, -1, -1, -1 };
        float[] bass = { 130.8f, 130.8f, 174.6f, 174.6f, 196f, 196f, 130.8f, 196f };
        var d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr; int b = (int)(t / beat); float lt = t - b * beat;
            float v = 0;
            if (mel[b] >= 0) { float f = scale[mel[b]]; v += (Mathf.Sin(2 * Mathf.PI * f * t) + 0.3f * Mathf.Sin(4 * Mathf.PI * f * t)) * Mathf.Exp(-lt * 5) * 0.35f; }
            int bb = b / 4; float blt = t - bb * 4 * beat; float bf = bass[bb % bass.Length];
            v += Mathf.Sin(2 * Mathf.PI * bf * t) * Mathf.Exp(-blt * 1.2f) * 0.25f;
            if (b % 2 == 1) v += Mathf.Sin(2 * Mathf.PI * bf * 2 * t) * Mathf.Exp(-lt * 8) * 0.1f;
            d[i] = v * 0.5f;
        }
        var c = AudioClip.Create("music", n, 1, sr, false); c.SetData(d, 0); return c;
    }

    Vector2 Cell(int c, int r) => new Vector2(c - W / 2f + 0.5f, H / 2f - 0.5f - r);
    bool IsWall(int c, int r) => c < 0 || r < 0 || c >= W || r >= H || wall[c, r];

    SpriteRenderer Spr(string name, Sprite s, Vector2 p, float scale, int order, Color col, Transform parent = null)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent ? parent : levelRoot, false);
        go.transform.localPosition = new Vector3(p.x, p.y, 0);
        go.transform.localScale = Vector3.one * scale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s; sr.sortingOrder = order; sr.color = col;
        if (mat) sr.sharedMaterial = mat;
        return sr;
    }

    void BuildLevel()
    {
        if (levelRoot) Destroy(levelRoot.gameObject);
        levelRoot = new GameObject("Level " + (level + 1)).transform;
        spinners.Clear(); movers.Clear(); spikes.Clear(); pickups.Clear(); clouds.Clear(); spikePads.Clear();
        got = 0;
        var L = Levels[level]; var m = L.map;
        H = m.Length; W = m[0].Length; wall = new bool[W, H];
        for (int r = 0; r < H; r++) for (int c = 0; c < W; c++) wall[c, r] = m[r][c] == '#';
        cam.backgroundColor = Hex(L.bg);
        Color fa = Hex(L.floorA), fb = Hex(L.floorB), wc = Hex(L.wall);
        var rnd = new System.Random(level * 7 + 3);

        // sky gradient, drifting clouds, board base with shadow
        var bgs = Spr("Sky", sGrad, Vector2.zero, 1, -50, Color.white); bgQuad = bgs.transform;
        var gt = sGrad.texture;
        for (int y = 0; y < gt.height; y++) { var gc = Color.Lerp(Hex(L.bg), Hex(L.bgTop), y / (gt.height - 1f)); for (int x = 0; x < gt.width; x++) gt.SetPixel(x, y, gc); }
        gt.Apply();
        for (int i = 0; i < 7; i++)
        {
            var cl = Spr("Cloud", sCloud, new Vector2((float)rnd.NextDouble() * 26 - 13, (float)rnd.NextDouble() * 12 - 6), 1.2f + (float)rnd.NextDouble() * 1.6f, -40, new Color(1, 1, 1, 0.55f + (float)rnd.NextDouble() * 0.3f));
            clouds.Add(new Cloud { t = cl.transform, speed = 0.15f + (float)rnd.NextDouble() * 0.3f });
        }
        var sh = Spr("BoardShadow", sBoard, new Vector2(0, -0.28f), 1, -21, new Color(0.25f, 0.12f, 0.35f, 0.22f));
        sh.drawMode = SpriteDrawMode.Sliced; sh.size = new Vector2(W + 0.5f, H + 0.5f);
        var bd = Spr("Board", sBoard, Vector2.zero, 1, -20, Color.Lerp(wc, Color.black, 0.18f));
        bd.drawMode = SpriteDrawMode.Sliced; bd.size = new Vector2(W + 0.5f, H + 0.5f);
        float mspeed = 2.3f + level * 0.45f, sspeed = 95 + level * 20;

        for (int r = 0; r < H; r++)
            for (int c = 0; c < W; c++)
            {
                var p = Cell(c, r); char ch = m[r][c];
                if (ch == '#')
                {
                    Spr("Wall", sWall, p, 1.04f, 5 + 2 * r, wc);
                    bool inner = c > 0 && r > 0 && c < W - 1 && r < H - 1;
                    if (rnd.NextDouble() < (inner ? 0.55 : 0.18))
                    {
                        Sprite dec = L.theme == 0 ? (rnd.Next(3) == 0 ? sLolli : sSprinkle) : L.theme == 1 ? sFlower : sTinyStar;
                        Color dc = L.theme == 1 ? Hex(new[] { "#FF8FB3", "#FFD24D", "#FFFFFF", "#B48CF0" }[rnd.Next(4)])
                                 : L.theme == 2 ? Hex(new[] { "#FFE066", "#FFFFFF", "#FFB3D1" }[rnd.Next(3)]) : Color.white;
                        var ds = Spr("Deco", dec, p + new Vector2(((float)rnd.NextDouble() - .5f) * 0.3f, 0.12f), 0.5f + (float)rnd.NextDouble() * 0.2f, 5 + r, dc);
                        ds.sortingOrder = 6 + 2 * r; ds.transform.localRotation = Quaternion.Euler(0, 0, ((float)rnd.NextDouble() - .5f) * 30);
                    }
                    continue;
                }
                Spr("Floor", sTile, p, 1, 0, (c + r) % 2 == 0 ? fa : fb);
                if (ch == 'S') startPos = p;
                else if (ch == '*')
                {
                    var pk = Spr("Star", sPickup, p, 0.62f, 26, Color.white);
                    pickups.Add(new Pickup { t = pk.transform, c = p, phase = c * 0.7f });
                }
                else if (ch == 'G')
                {
                    goalPos = p;
                    goal = Spr("Goal", sGoal, p, 1.05f, 3, Color.white).transform;
                    goalRing = Spr("GoalRing", sRing, p, 1.35f, 2, new Color(1, 1, 1, 0.9f)).transform;
                }
                else if (ch == '^')
                {
                    spikePads.Add(Spr("SpikePad", sSpikePad, p, 0.92f, 1, Color.white).transform);
                    var up = Spr("Spike", sSpikeUp, p, 0.9f, 2, Color.white);
                    spikes.Add(new Spike { up = up.transform, upSr = up, c = p, offset = (c + r) * 0.33f });
                }
                else if (ch == 'R')
                {
                    var bar = Spr("Spinner", sBar, p, 1, 30, Color.white);
                    Spr("Hub", sHub, Vector2.zero, 0.45f, 31, Color.white, bar.transform);
                    Spr("SpinnerShadow", sShadow, p + new Vector2(0, -0.1f), 0.8f, 1, new Color(0, 0, 0, 0.5f));
                    spinners.Add(new Spinner { t = bar.transform, c = p, ang = (c * 37 + r * 11) % 180, speed = ((c + r) % 2 == 0 ? 1 : -1) * sspeed });
                }
                else if (ch == 'H' || ch == 'V')
                {
                    bool v = ch == 'V';
                    int dc = v ? 0 : 1, dr = v ? 1 : 0, a = 0, b = 0;
                    while (!IsWall(c - dc * (a + 1), r - dr * (a + 1))) a++;
                    while (!IsWall(c + dc * (b + 1), r + dr * (b + 1))) b++;
                    var sr = Spr("Neon", sNeon, p, 1, 28, Color.white);
                    if (v) sr.transform.localRotation = Quaternion.Euler(0, 0, 90);
                    movers.Add(new Mover
                    {
                        t = sr.transform, vertical = v, speed = mspeed, phase = (c + r) * 0.17f,
                        a = Cell(c - dc * a, r - dr * a), b = Cell(c + dc * b, r + dr * b), pos = p
                    });
                }
            }

        pShadow = Spr("PlayerShadow", sShadow, startPos, 0.62f, 19, new Color(0, 0, 0, 0.6f)).transform;
        player = new GameObject("Player").transform; player.SetParent(levelRoot, false);
        body = Spr("Body", sBody, Vector2.zero, 0.78f, 40, Color.white, player).transform;
        antenna = Spr("Antenna", sAntenna, new Vector2(0, 0.3f), 0.5f, 39, Color.white, player).transform;
        eyesSr = Spr("Face", sEyes, Vector2.zero, 0.78f, 41, Color.white, player);
        eyes = eyesSr.transform;
        introTimer = 2.4f;
        ResetPlayer();
    }

    void ResetPlayer()
    {
        playerPos = startPos; vel = Vector2.zero; invuln = 0.7f; got = 0;
        foreach (var pk in pickups) pk.t.gameObject.SetActive(true);
        timeLeft = Levels[level].time;
        player.gameObject.SetActive(true); pShadow.gameObject.SetActive(true);
    }

    // ---------------- loop ----------------
    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f), tt = Time.time;
        FitCamera();

        foreach (var s in spinners) { s.ang += s.speed * dt; s.t.localRotation = Quaternion.Euler(0, 0, s.ang); }
        foreach (var mv in movers)
        {
            float dist = Mathf.Max(0.5f, Vector2.Distance(mv.a, mv.b));
            float k = Mathf.PingPong(tt * mv.speed / dist + mv.phase, 1);
            k = k * k * (3 - 2 * k);
            mv.pos = Vector2.Lerp(mv.a, mv.b, k);
            mv.t.localPosition = mv.pos;
        }
        for (int i = 0; i < spikes.Count; i++)
        {
            var sp = spikes[i];
            float ph = Mathf.Repeat(tt + sp.offset, 2.4f);
            float warn = ph > 2.0f ? Mathf.Sin(tt * 60) * 0.04f : 0;
            spikePads[i].localPosition = sp.c + new Vector2(warn, 0);
            float target = ph < 1.15f ? 1 : 0;
            sp.amount = Mathf.MoveTowards(sp.amount, target, dt * 7);
            sp.up.localScale = new Vector3(0.9f, 0.9f * Mathf.Max(0.05f, sp.amount), 1);
            sp.up.localPosition = sp.c + new Vector2(0, -0.4f * (1 - sp.amount));
            sp.upSr.color = new Color(1, 1, 1, Mathf.Clamp01(sp.amount * 3));
        }
        if (goal)
        {
            float g = 1.05f + Mathf.Sin(tt * 4) * 0.06f;
            goal.localScale = new Vector3(g, g, 1); goal.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(tt * 2) * 8);
            goalRing.localRotation = Quaternion.Euler(0, 0, -tt * 40);
        }
        foreach (var pk in pickups)
        {
            if (!pk.t.gameObject.activeSelf) continue;
            pk.t.localPosition = pk.c + new Vector2(0, Mathf.Sin(tt * 3 + pk.phase) * 0.08f);
            pk.t.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(tt * 2 + pk.phase) * 15);
            float ps = 0.62f + Mathf.Sin(tt * 5 + pk.phase) * 0.04f; pk.t.localScale = new Vector3(ps, ps, 1);
            if (state == State.Playing && Vector2.Distance(playerPos, pk.c) < 0.5f)
            {
                pk.t.gameObject.SetActive(false); got++; Play(aDing);
                for (int k = 0; k < 10; k++)
                {
                    float a = k / 10f * Mathf.PI * 2;
                    AddBit(sTinyStar, pk.c, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 2.6f, Hex(k % 2 == 0 ? "#FFD24D" : "#FFF3A8"), 0.3f, 0);
                }
            }
        }
        foreach (var cl in clouds)
        {
            var cp = cl.t.localPosition; cp.x += cl.speed * dt;
            float lim = cam.orthographicSize * cam.aspect + 3;
            if (cp.x > lim) cp.x = -lim;
            cl.t.localPosition = cp;
        }
        if (bgQuad)
        {
            float hh = cam.orthographicSize * 2 + 1;
            bgQuad.localPosition = new Vector2(0, cam.transform.position.y);
            bgQuad.localScale = new Vector3(hh * cam.aspect + 2, hh, 1);
        }

        if (state == State.Playing)
        {
            timeLeft -= dt; invuln -= dt;
            Vector2 input = ReadMove();
            vel = Vector2.MoveTowards(vel, input * Speed, 32 * dt);
            playerPos += vel * dt;
            ResolveWalls();
            trailTimer -= dt;
            if (vel.magnitude > 1.5f && trailTimer <= 0)
            {
                trailTimer = 0.06f;
                string[] tc = { "#FFB3D1", "#FFE066", "#A8E6FF", "#C9B5FB" };
                AddBit(rng.Next(2) == 0 ? sTinyStar : sDot, playerPos + new Vector2(0, -0.18f) - vel.normalized * 0.2f,
                    new Vector2((float)(rng.NextDouble() - .5f), 0.6f), Hex(tc[rng.Next(tc.Length)]), 0.13f, 0, 0.6f);
            }
            if (invuln <= 0 && HitHazard()) Die("Ouch! Try again");
            else if (timeLeft <= 0) Die("Time's up!");
            else if (Vector2.Distance(playerPos, goalPos) < 0.5f) LevelClear();
        }
        else if (state == State.Dead)
        {
            stateTimer -= dt;
            if (stateTimer <= 0) { ResetPlayer(); state = State.Playing; }
        }
        else if (state == State.Clear)
        {
            stateTimer -= dt;
            if (stateTimer <= 0)
            {
                level++;
                if (level >= Levels.Length) { level = Levels.Length - 1; state = State.Won; Play(aWin); Confetti(Vector2.zero, 120); }
                else { BuildLevel(); state = State.Playing; Play(aStart); }
            }
        }

        // player visuals
        if (player)
        {
            player.localPosition = playerPos;
            pShadow.localPosition = playerPos + new Vector2(0, -0.24f);
            float moving = Mathf.Clamp01(vel.magnitude / Speed);
            float bob = Mathf.Abs(Mathf.Sin(tt * 13)) * 0.07f * moving + Mathf.Sin(tt * 3) * 0.015f;
            body.localPosition = eyes.localPosition = new Vector2(0, bob);
            float sq = Mathf.Sin(tt * 26) * 0.035f * moving;
            body.localScale = eyes.localScale = new Vector3(0.78f + sq, 0.78f - sq, 1);
            Vector2 look = vel.sqrMagnitude > 0.01f ? vel.normalized * 0.06f : Vector2.zero;
            eyes.localPosition = new Vector2(look.x, bob + look.y);
            bool blink = state == State.Playing && invuln > 0 && Mathf.Repeat(tt * 10, 1) < 0.5f;
            body.GetComponent<SpriteRenderer>().color = blink ? new Color(1, 1, 1, 0.45f) : Color.white;
            blinkTimer -= dt; if (blinkTimer < -0.13f) blinkTimer = 2 + (float)rng.NextDouble() * 2.5f;
            eyesSr.sprite = blinkTimer < 0 ? sEyesClosed : sEyes;
            // springy antenna leans against the movement
            float targetAng = -vel.x * 7;
            antVel += ((targetAng - antAng) * 120 - antVel * 9) * dt; antAng += antVel * dt;
            antenna.localPosition = new Vector2(0, 0.3f + bob);
            antenna.localRotation = Quaternion.Euler(0, 0, antAng);
        }

        for (int i = bits.Count - 1; i >= 0; i--)
        {
            var b = bits[i];
            b.v.y -= b.grav * dt; b.v *= 1 - 1.5f * dt; b.life -= dt;
            b.t.localPosition = (Vector2)b.t.localPosition + b.v * dt;
            b.t.Rotate(0, 0, b.spin * dt);
            float k = b.life / b.max; b.t.localScale = Vector3.one * b.size * Mathf.Min(1, k * 2);
            var c = b.sr.color; c.a = Mathf.Clamp01(k * 2); b.sr.color = c;
            if (b.life <= 0) { Destroy(b.t.gameObject); bits.RemoveAt(i); }
        }
        msgTimer -= dt; introTimer -= dt;
    }

    void FitCamera()
    {
        if (!cam) return;
        float aspect = Mathf.Max(0.3f, cam.aspect);
        cam.orthographicSize = Mathf.Max(H / 2f + 1.1f, (W / 2f + 0.5f) / aspect);
        shake = Mathf.Max(0, shake - Time.deltaTime);
        Vector2 sk = shake > 0 ? Random.insideUnitCircle * shake * 0.5f : Vector2.zero;
        cam.transform.position = new Vector3(sk.x, 0.45f + sk.y, -10);
    }

    Vector2 ReadMove()
    {
        Vector2 v = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if (k != null)
        {
            if (k.leftArrowKey.isPressed || k.aKey.isPressed) v.x -= 1;
            if (k.rightArrowKey.isPressed || k.dKey.isPressed) v.x += 1;
            if (k.upArrowKey.isPressed || k.wKey.isPressed) v.y += 1;
            if (k.downArrowKey.isPressed || k.sKey.isPressed) v.y -= 1;
        }
        var g = Gamepad.current;
        if (g != null) v += g.leftStick.ReadValue() + g.dpad.ReadValue();
#else
        v = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
#endif
        return Vector2.ClampMagnitude(v, 1);
    }

    void ResolveWalls()
    {
        for (int it = 0; it < 3; it++)
        {
            int pc = Mathf.RoundToInt(playerPos.x + W / 2f - 0.5f), pr = Mathf.RoundToInt(H / 2f - 0.5f - playerPos.y);
            for (int r = pr - 1; r <= pr + 1; r++)
                for (int c = pc - 1; c <= pc + 1; c++)
                {
                    if (!IsWall(c, r)) continue;
                    var cc = Cell(c, r);
                    var q = new Vector2(Mathf.Clamp(playerPos.x, cc.x - 0.5f, cc.x + 0.5f), Mathf.Clamp(playerPos.y, cc.y - 0.5f, cc.y + 0.5f));
                    var d = playerPos - q; float dist = d.magnitude;
                    if (dist < R)
                    {
                        if (dist < 1e-4f) { playerPos = startPos; return; }
                        playerPos += d / dist * (R - dist);
                        if (Mathf.Abs(d.x) > Mathf.Abs(d.y)) vel.x = 0; else vel.y = 0;
                    }
                }
        }
    }

    bool HitHazard()
    {
        float pr = R * 0.85f;
        foreach (var s in spinners)
        {
            float a = s.ang * Mathf.Deg2Rad; var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 1.3f;
            if (DistSeg(playerPos, s.c - dir, s.c + dir) < pr + 0.18f) return true;
        }
        foreach (var mv in movers)
        {
            var half = mv.vertical ? new Vector2(0.5f, 0.15f) : new Vector2(0.15f, 0.5f);
            var q = new Vector2(Mathf.Clamp(playerPos.x, mv.pos.x - half.x, mv.pos.x + half.x), Mathf.Clamp(playerPos.y, mv.pos.y - half.y, mv.pos.y + half.y));
            if ((playerPos - q).magnitude < pr) return true;
        }
        foreach (var sp in spikes)
            if (sp.amount > 0.6f && Mathf.Abs(playerPos.x - sp.c.x) < 0.42f && Mathf.Abs(playerPos.y - sp.c.y) < 0.42f) return true;
        return false;
    }

    static float DistSeg(Vector2 p, Vector2 a, Vector2 b)
    {
        var ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
        return Vector2.Distance(p, a + ab * t);
    }

    void Die(string why)
    {
        state = State.Dead; stateTimer = 0.9f; deaths++; shake = 0.35f;
        msg = why; msgTimer = 1.3f; Play(aOops);
        for (int i = 0; i < 14; i++)
        {
            float a = i / 14f * Mathf.PI * 2;
            AddBit(sHeart, playerPos, new Vector2(Mathf.Cos(a), Mathf.Sin(a) + 0.6f) * 3.2f, Hex(i % 2 == 0 ? "#FF7AA8" : "#FFB3CF"), 0.32f);
        }
        player.gameObject.SetActive(false); pShadow.gameObject.SetActive(false);
    }

    void LevelClear()
    {
        state = State.Clear; stateTimer = 1.8f;
        totalTime += Levels[level].time - timeLeft; gotTotal += got;
        Play(aClear); Confetti(goalPos, 60);
        msg = level < Levels.Length - 1 ? "Level clear!" : ""; msgTimer = 1.8f;
    }

    void Confetti(Vector2 at, int n)
    {
        string[] cols = { "#FF7AA8", "#FFD24D", "#7AD7F0", "#9B7BEA", "#6EE0A8", "#FF9F6B" };
        for (int i = 0; i < n; i++)
        {
            var v = new Vector2((float)(rng.NextDouble() * 2 - 1) * 6, (float)(rng.NextDouble() * 6 + 3));
            AddBit(rng.Next(3) == 0 ? sHeart : sDot, at, v, Hex(cols[rng.Next(cols.Length)]), 0.18f + (float)rng.NextDouble() * 0.15f);
        }
    }

    void AddBit(Sprite s, Vector2 p, Vector2 v, Color c, float size, float grav = 6, float lifeMul = 1)
    {
        var sr = Spr("Bit", s, p, size, 60, c, null);
        sr.transform.SetParent(null, true);
        float life = (1.2f + (float)rng.NextDouble() * 0.8f) * lifeMul;
        bits.Add(new Bit { t = sr.transform, sr = sr, v = v, life = life, max = life, spin = (float)(rng.NextDouble() * 2 - 1) * 400, size = size, grav = grav });
    }

    void StartGame()
    {
        level = 0; deaths = 0; totalTime = 0; gotTotal = 0;
        BuildLevel(); state = State.Playing; Play(aStart);
    }

    // ---------------- HUD (IMGUI) ----------------
    void OnGUI()
    {
        if (roundStyle == null)
        {
            roundStyle = new GUIStyle { border = new RectOffset(22, 22, 22, 22) };
            roundStyle.normal.background = roundTex;
            textStyle = new GUIStyle(GUI.skin.label) { wordWrap = false };
        }
        float s = Screen.height / 720f, VW = Screen.width / s;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
        var e = Event.current;
        var L = Levels[level];

        if (state != State.Title && state != State.Won)
        {
            bool low = timeLeft < 10 && state == State.Playing;
            Pill(new Rect(24, 18, 190, 58), low ? Hex("#FF6B8B") : Color.white);
            Text(new Rect(24, 18, 190, 58), "Time  " + Clock(Mathf.Max(0, timeLeft)), 28, low ? Color.white : Hex("#5B3B8C"), TextAnchor.MiddleCenter, true);
            Pill(new Rect(226, 18, 330, 58), new Color(1, 1, 1, 0.85f));
            Text(new Rect(226, 18, 330, 58), "Level " + (level + 1) + "/3  •  " + L.name, 24, Hex("#5B3B8C"), TextAnchor.MiddleCenter, true);
            Pill(new Rect(568, 18, 150, 58), new Color(1, 1, 1, 0.85f));
            GUI.color = Hex("#FFC83D"); GUI.DrawTexture(new Rect(584, 29, 36, 36), starTex); GUI.color = Color.white;
            Text(new Rect(622, 18, 90, 58), got + " / 3", 26, Hex("#5B3B8C"), TextAnchor.MiddleLeft, true);
            Pill(new Rect(VW - 194, 18, 170, 58), new Color(1, 1, 1, 0.85f));
            Text(new Rect(VW - 194, 18, 170, 58), "Oops: " + deaths, 24, Hex("#5B3B8C"), TextAnchor.MiddleCenter, true);
        }
        if (SmallBtn(new Rect(VW - 194, 86, 170, 44), muted ? "Music: off" : "Music: on") ||
            (e.type == EventType.KeyDown && e.keyCode == KeyCode.M))
        { muted = !muted; if (music) music.mute = muted; if (e.type != EventType.Used) e.Use(); }

        if (introTimer > 0 && state == State.Playing)
        {
            float k = introTimer > 2.0f ? (2.4f - introTimer) / 0.4f : introTimer < 0.4f ? introTimer / 0.4f : 1;
            k = 1 - (1 - k) * (1 - k);
            float bw = 520, bx = VW / 2 - bw / 2, by = -120 + k * 250;
            Pill(new Rect(bx, by + 10, bw, 110), new Color(0.35f, 0.2f, 0.5f, 0.25f));
            Pill(new Rect(bx, by, bw, 110), Color.white);
            Text(new Rect(bx, by + 12, bw, 30), "Level " + (level + 1), 22, Hex("#9A86BC"), TextAnchor.MiddleCenter, true);
            Text(new Rect(bx, by + 40, bw, 56), L.name, 44, Hex(L.wall) * 0.75f + new Color(0, 0, 0, 1), TextAnchor.MiddleCenter, true);
        }

        if (msgTimer > 0 && msg != "")
        {
            float a = Mathf.Clamp01(msgTimer * 3), w = 460;
            var r = new Rect(VW / 2 - w / 2, 300, w, 96);
            Pill(new Rect(r.x, r.y + 8, r.width, r.height), new Color(0.35f, 0.2f, 0.5f, 0.25f * a));
            Pill(r, new Color(1, 1, 1, a));
            Text(r, msg, 44, new Color(0.36f, 0.23f, 0.55f, a), TextAnchor.MiddleCenter, true);
        }

        if (state == State.Title) TitleCard(VW, e);
        if (state == State.Won) WinCard(VW, e);
        GUI.matrix = Matrix4x4.identity;
    }

    void TitleCard(float VW, Event e)
    {
        Dim(VW);
        float w = 640, h = 560, x = VW / 2 - w / 2, y = 80;
        Pill(new Rect(x, y + 12, w, h), new Color(0.35f, 0.2f, 0.5f, 0.25f));
        Pill(new Rect(x, y, w, h), Color.white);
        Text(new Rect(x, y + 26, w, 80), "Cute Maze Puzzle", 58, Hex("#5B3B8C"), TextAnchor.MiddleCenter, true);
        Text(new Rect(x, y + 98, w, 36), "Help the little blob reach the green star!", 24, Hex("#8E78B5"), TextAnchor.MiddleCenter, false);

        string[] lines = { "Red spinner - it keeps turning", "Blue neon - slides back and forth", "Yellow spikes - pop up and down", "Gold stars - collect all 3!", "Green star - the goal" };
        Sprite[] icons = { sBar, sNeon, sSpikeUp, sPickup, sGoal };
        for (int i = 0; i < 5; i++)
        {
            float ly = y + 150 + i * 52;
            var ir = new Rect(x + 110, ly, 46, 46);
            var tex = icons[i].texture; float ar = tex.width / (float)tex.height;
            var dr = ar > 1 ? new Rect(ir.x, ir.y + 25 - 25 / ar, 50, 50 / ar) : new Rect(ir.x + 25 - 25 * ar, ir.y, 50 * ar, 50);
            GUI.DrawTexture(dr, tex);
            Text(new Rect(x + 180, ly, 400, 50), lines[i], 24, Hex("#4A3270"), TextAnchor.MiddleLeft, false);
        }
        Text(new Rect(x, y + 418, w, 30), "Move: Arrow keys or WASD.  Touch a trap = restart the level.", 19, Hex("#9A86BC"), TextAnchor.MiddleCenter, false);
        if (Btn(new Rect(x + w / 2 - 130, y + 462, 260, 70), "Play", Hex("#FF7AA8")) ||
            (e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.Space)))
        { if (e.type != EventType.Used) e.Use(); StartGame(); }
    }

    void WinCard(float VW, Event e)
    {
        Dim(VW);
        float w = 560, h = 440, x = VW / 2 - w / 2, y = 140;
        Pill(new Rect(x, y + 12, w, h), new Color(0.35f, 0.2f, 0.5f, 0.25f));
        Pill(new Rect(x, y, w, h), Color.white);
        Text(new Rect(x, y + 30, w, 80), "You Win!", 66, Hex("#5B3B8C"), TextAnchor.MiddleCenter, true);
        int stars = gotTotal >= 9 ? 3 : gotTotal >= 5 ? 2 : 1;
        for (int k = 0; k < 3; k++)
        {
            GUI.color = k < stars ? Hex("#FFC83D") : new Color(0.87f, 0.84f, 0.92f);
            float bounce = Mathf.Sin(Time.time * 3 + k) * 4;
            GUI.DrawTexture(new Rect(x + w / 2 - 135 + k * 95, y + 128 + bounce, 80, 80), starTex);
        }
        GUI.color = Color.white;
        Text(new Rect(x, y + 230, w, 40), "All 3 levels done in " + Clock(totalTime), 26, Hex("#4A3270"), TextAnchor.MiddleCenter, true);
        Text(new Rect(x, y + 268, w, 34), "Stars collected: " + gotTotal + " / 9   •   Oops: " + deaths, 22, Hex("#8E78B5"), TextAnchor.MiddleCenter, false);
        if (Btn(new Rect(x + w / 2 - 130, y + 334, 260, 70), "Play again", Hex("#FF7AA8"))) StartGame();
    }

    void Dim(float VW)
    {
        GUI.color = new Color(0.3f, 0.15f, 0.45f, 0.35f);
        GUI.DrawTexture(new Rect(0, 0, VW, 720), Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    void Pill(Rect r, Color c)
    {
        if (Event.current.type != EventType.Repaint) return;
        GUI.color = c; roundStyle.Draw(r, false, false, false, false); GUI.color = Color.white;
    }

    void Text(Rect r, string t, int size, Color c, TextAnchor al, bool bold)
    {
        textStyle.fontSize = size; textStyle.alignment = al; textStyle.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        textStyle.normal.textColor = c; GUI.Label(r, t, textStyle);
    }

    bool Btn(Rect r, string t, Color col)
    {
        var e = Event.current; bool hover = r.Contains(e.mousePosition);
        var d = hover ? new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6) : r;
        Pill(new Rect(d.x, d.y + 7, d.width, d.height), new Color(col.r * 0.6f, col.g * 0.6f, col.b * 0.6f, 0.7f));
        Pill(d, hover ? Color.Lerp(col, Color.white, 0.15f) : col);
        Text(d, t, 30, Color.white, TextAnchor.MiddleCenter, true);
        if (e.type == EventType.MouseDown && e.button == 0 && hover) { e.Use(); return true; }
        return false;
    }

    bool SmallBtn(Rect r, string t)
    {
        var e = Event.current; bool hover = r.Contains(e.mousePosition);
        Pill(r, new Color(1, 1, 1, hover ? 0.95f : 0.7f));
        Text(r, t, 19, Hex("#6E58A0"), TextAnchor.MiddleCenter, true);
        if (e.type == EventType.MouseDown && e.button == 0 && hover) { e.Use(); return true; }
        return false;
    }

    static string Clock(float sec) { int t = Mathf.CeilToInt(sec); return (t / 60) + ":" + (t % 60).ToString("00"); }

    // ---------------- procedural art ----------------
    class Pic
    {
        public int w, h; public Color[] p;
        public Pic(int w, int h) { this.w = w; this.h = h; p = new Color[w * h]; }
        void Put(int x, int y, Color c, float cov)
        {
            if (x < 0 || y < 0 || x >= w || y >= h) return;
            float a = c.a * Mathf.Clamp01(cov); if (a <= 0) return;
            int i = y * w + x; var d = p[i]; float oa = a + d.a * (1 - a);
            p[i] = new Color((c.r * a + d.r * d.a * (1 - a)) / oa, (c.g * a + d.g * d.a * (1 - a)) / oa, (c.b * a + d.b * d.a * (1 - a)) / oa, oa);
        }
        public void Ell(float cx, float cy, float rx, float ry, Color c)
        {
            for (int y = (int)(cy - ry - 2); y <= cy + ry + 2; y++)
                for (int x = (int)(cx - rx - 2); x <= cx + rx + 2; x++)
                {
                    float dx = (x + .5f - cx) / rx, dy = (y + .5f - cy) / ry;
                    Put(x, y, c, (1 - Mathf.Sqrt(dx * dx + dy * dy)) * Mathf.Min(rx, ry) + .5f);
                }
        }
        public void Glow(float cx, float cy, float rx, float ry, Color c)
        {
            for (int y = (int)(cy - ry); y <= cy + ry; y++)
                for (int x = (int)(cx - rx); x <= cx + rx; x++)
                {
                    float dx = (x + .5f - cx) / rx, dy = (y + .5f - cy) / ry, k = Mathf.Clamp01(1 - Mathf.Sqrt(dx * dx + dy * dy));
                    Put(x, y, c, k * k);
                }
        }
        public void RRect(float x0, float y0, float x1, float y1, float rad, Color c)
        {
            float cx = (x0 + x1) / 2, cy = (y0 + y1) / 2, hw = (x1 - x0) / 2 - rad, hh = (y1 - y0) / 2 - rad;
            for (int y = (int)y0 - 1; y <= y1; y++)
                for (int x = (int)x0 - 1; x <= x1; x++)
                {
                    float qx = Mathf.Max(Mathf.Abs(x + .5f - cx) - hw, 0), qy = Mathf.Max(Mathf.Abs(y + .5f - cy) - hh, 0);
                    Put(x, y, c, .5f - (Mathf.Sqrt(qx * qx + qy * qy) - rad));
                }
        }
        public void Poly(Vector2[] pts, Color c)
        {
            float x0 = 1e9f, y0 = 1e9f, x1 = -1e9f, y1 = -1e9f;
            foreach (var q in pts) { x0 = Mathf.Min(x0, q.x); y0 = Mathf.Min(y0, q.y); x1 = Mathf.Max(x1, q.x); y1 = Mathf.Max(y1, q.y); }
            for (int y = (int)y0 - 1; y <= y1 + 1; y++)
                for (int x = (int)x0 - 1; x <= x1 + 1; x++)
                {
                    float cov = 0;
                    for (int j = 0; j < 3; j++) for (int i = 0; i < 3; i++)
                            if (InPoly(pts, new Vector2(x + (i + .5f) / 3, y + (j + .5f) / 3))) cov += 1 / 9f;
                    Put(x, y, c, cov);
                }
        }
        public void Smile(float cx, float cy, float r, float th, Color c)
        {
            for (int y = (int)(cy - r - th - 1); y <= cy + 1; y++)
                for (int x = (int)(cx - r - th - 1); x <= cx + r + th + 1; x++)
                {
                    float dx = x + .5f - cx, dy = y + .5f - cy;
                    Put(x, y, c, Mathf.Clamp01(th - Mathf.Abs(Mathf.Sqrt(dx * dx + dy * dy) - r) + .5f) * Mathf.Clamp01(-dy + .5f));
                }
        }
        public void Heart(float cx, float cy, float s, Color c)
        {
            for (int y = (int)(cy - s * 1.1f); y <= cy + s * 1.3f; y++)
                for (int x = (int)(cx - s * 1.2f); x <= cx + s * 1.2f; x++)
                {
                    float cov = 0;
                    for (int j = 0; j < 2; j++) for (int i = 0; i < 2; i++)
                        {
                            float X = (x + .25f + .5f * i - cx) / s, Y = (y + .25f + .5f * j - cy) / s, a = X * X + Y * Y - 1;
                            if (a * a * a - X * X * Y * Y * Y <= 0) cov += .25f;
                        }
                    Put(x, y, c, cov);
                }
        }
        public Texture2D Tex()
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            t.SetPixels(p); t.Apply(); return t;
        }
        public Sprite Spr(float ppu) { var t = Tex(); return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(.5f, .5f), ppu); }
        public Sprite Spr(float ppu, Vector2 pivot) { var t = Tex(); return Sprite.Create(t, new Rect(0, 0, w, h), pivot, ppu); }
        public Sprite Sliced(float ppu, float b) { var t = Tex(); return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(.5f, .5f), ppu, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b)); }
    }

    static bool InPoly(Vector2[] p, Vector2 q)
    {
        bool c = false;
        for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
            if ((p[i].y > q.y) != (p[j].y > q.y) && q.x < (p[j].x - p[i].x) * (q.y - p[i].y) / (p[j].y - p[i].y) + p[i].x) c = !c;
        return c;
    }

    static Vector2[] StarPts(float cx, float cy, float ro, float ri)
    {
        var pts = new Vector2[10];
        for (int i = 0; i < 10; i++)
        {
            float a = Mathf.PI / 2 + i * Mathf.PI / 5, r = i % 2 == 0 ? ro : ri;
            pts[i] = new Vector2(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r);
        }
        return pts;
    }

    void MakeArt()
    {
        var P = new Pic(8, 8); for (int i = 0; i < 64; i++) P.p[i] = Color.white; sSquare = P.Spr(8);

        // candy block wall (white-ish, tinted per level)
        P = new Pic(64, 64);
        P.RRect(1, 1, 63, 63, 13, new Color(0.78f, 0.78f, 0.8f));
        P.RRect(1, 9, 63, 63, 13, Color.white);
        P.Ell(20, 50, 10, 5, new Color(1, 1, 1, 0.9f));
        sWall = P.Spr(64);

        P = new Pic(64, 64); P.Glow(32, 32, 31, 20, new Color(0, 0, 0, 0.45f)); sShadow = P.Spr(64);
        P = new Pic(64, 64); P.Ell(32, 32, 30, 30, Color.white); sDot = P.Spr(64);
        P = new Pic(64, 64); P.Heart(32, 30, 22, Color.white); sHeart = P.Spr(64);

        // blob player
        P = new Pic(128, 128);
        P.Ell(64, 58, 58, 54, Hex("#FF86B4"));
        P.Ell(64, 46, 38, 28, Hex("#FFCCE0"));
        P.Ell(42, 92, 15, 9, new Color(1, 1, 1, 0.75f));
        P.Ell(30, 12, 14, 8, Hex("#F06A9D")); P.Ell(98, 12, 14, 8, Hex("#F06A9D"));
        sBody = P.Spr(128);
        P = new Pic(128, 128);
        var dark = Hex("#3B2A35");
        foreach (float ex in new[] { 44f, 84f })
        {
            P.Ell(ex, 70, 10, 12, dark); P.Ell(ex + 3, 75, 4, 4, Color.white); P.Ell(ex - 3, 65, 2, 2, Color.white);
        }
        P.Ell(28, 56, 10, 6, new Color(1, 0.4f, 0.55f, 0.7f)); P.Ell(100, 56, 10, 6, new Color(1, 0.4f, 0.55f, 0.7f));
        P.Smile(64, 60, 7, 2.2f, dark);
        sEyes = P.Spr(128);

        // red candy spinner
        P = new Pic(256, 44);
        P.RRect(0, 0, 256, 44, 22, Hex("#E8456A"));
        P.RRect(0, 6, 256, 44, 19, Hex("#FF6A88"));
        for (int i = 0; i < 7; i++) P.Ell(28 + i * 33, 26, 6, 6, new Color(1, 1, 1, 0.85f));
        sBar = P.Spr(256 / 2.6f);
        P = new Pic(64, 64); P.Ell(32, 32, 30, 30, Hex("#C2304F")); P.Ell(32, 34, 22, 22, Hex("#FFD1DC")); P.Ell(26, 40, 6, 4, Color.white); sHub = P.Spr(64);

        // blue neon bar (vertical)
        P = new Pic(72, 200);
        P.Glow(36, 100, 36, 100, new Color(0.35f, 0.8f, 1f, 0.7f));
        P.RRect(22, 10, 50, 190, 14, Hex("#3FB8FF"));
        P.RRect(29, 16, 43, 184, 7, Hex("#D8F5FF"));
        sNeon = P.Spr(200 / 1.05f);

        // yellow spikes
        P = new Pic(64, 64);
        P.RRect(3, 3, 61, 61, 12, new Color(0.98f, 0.86f, 0.55f, 0.75f));
        for (int i = 0; i < 3; i++) P.Ell(16 + i * 16, 16, 4, 3, new Color(0.85f, 0.62f, 0.1f, 0.6f));
        sSpikePad = P.Spr(64);
        P = new Pic(64, 64);
        for (int i = 0; i < 3; i++)
        {
            float bx = 6 + i * 18;
            P.Poly(new[] { new Vector2(bx, 6), new Vector2(bx + 18, 6), new Vector2(bx + 9, 58) }, Hex("#F2B705"));
            P.Poly(new[] { new Vector2(bx + 3, 8), new Vector2(bx + 9, 8), new Vector2(bx + 9, 52) }, Hex("#FFE48A"));
        }
        sSpikeUp = P.Spr(64);

        // green star goal
        P = new Pic(128, 128);
        P.Glow(64, 64, 64, 64, new Color(0.45f, 0.95f, 0.55f, 0.7f));
        P.Ell(64, 64, 46, 46, Hex("#5ED68A"));
        P.Ell(64, 64, 38, 38, Hex("#A6F2BF"));
        P.Poly(StarPts(64, 62, 32, 14), Color.white);
        P.Poly(StarPts(64, 62, 24, 10), Hex("#FFE066"));
        sGoal = P.Spr(128);

        // floor tile with soft grout, board base, sky gradient, cloud
        P = new Pic(32, 32); P.RRect(0.8f, 0.8f, 31.2f, 31.2f, 6, Color.white); P.Ell(9, 24, 4, 2.5f, new Color(1, 1, 1, 0.6f)); sTile = P.Spr(32);
        P = new Pic(64, 64); P.RRect(0, 0, 64, 64, 24, Color.white); sBoard = P.Sliced(64, 24);
        P = new Pic(64, 64); for (int i = 0; i < P.p.Length; i++) P.p[i] = Color.white; sGrad = P.Spr(64);
        P = new Pic(128, 64);
        P.Ell(40, 26, 30, 20, Color.white); P.Ell(70, 34, 32, 26, Color.white); P.Ell(96, 24, 26, 18, Color.white); P.RRect(14, 6, 118, 26, 10, Color.white);
        sCloud = P.Spr(64);

        // antenna with a heart (pivot at its base so it can wobble)
        P = new Pic(64, 96);
        P.RRect(29, 0, 35, 64, 3, Hex("#F06A9D"));
        P.Heart(32, 72, 15, Hex("#FF4F86")); P.Ell(26, 78, 4, 3, new Color(1, 1, 1, 0.8f));
        sAntenna = P.Spr(96, new Vector2(0.5f, 0));

        // happy closed eyes for blinking
        P = new Pic(128, 128);
        P.Smile(44, 72, 9, 2.6f, dark); P.Smile(84, 72, 9, 2.6f, dark);
        P.Ell(28, 56, 10, 6, new Color(1, 0.4f, 0.55f, 0.7f)); P.Ell(100, 56, 10, 6, new Color(1, 0.4f, 0.55f, 0.7f));
        P.Smile(64, 60, 7, 2.2f, dark);
        sEyesClosed = P.Spr(128);

        // collectible gold star
        P = new Pic(96, 96);
        P.Glow(48, 48, 48, 48, new Color(1f, 0.85f, 0.3f, 0.6f));
        P.Poly(StarPts(48, 46, 38, 17), Hex("#F2A900"));
        P.Poly(StarPts(48, 48, 33, 15), Hex("#FFD23F"));
        P.Poly(StarPts(48, 50, 18, 8), Hex("#FFF0A0"));
        P.Ell(38, 60, 5, 3, Color.white);
        sPickup = P.Spr(96);

        // dotted ring around the goal
        P = new Pic(128, 128);
        for (int i = 0; i < 14; i++) { float a = i / 14f * Mathf.PI * 2; P.Ell(64 + Mathf.Cos(a) * 56, 64 + Mathf.Sin(a) * 56, 5, 5, new Color(1, 1, 1, i % 2 == 0 ? 1 : 0.6f)); }
        sRing = P.Spr(128);

        // wall decorations
        P = new Pic(64, 64);
        for (int i = 0; i < 5; i++) { float a = Mathf.PI / 2 + i * Mathf.PI * 2 / 5; P.Ell(32 + Mathf.Cos(a) * 14, 32 + Mathf.Sin(a) * 14, 11, 11, Color.white); }
        P.Ell(32, 32, 9, 9, new Color(1f, 0.85f, 0.45f));
        sFlower = P.Spr(64);
        P = new Pic(64, 64);
        string[] sc = { "#FF6F9C", "#5CC8FF", "#FFD23F", "#7BE495", "#B48CF0", "#FF9F6B" };
        for (int i = 0; i < 9; i++) P.RRect(8 + (i * 23) % 44, 10 + (i * 17) % 40, 8 + (i * 23) % 44 + 12, 10 + (i * 17) % 40 + 6, 3, Hex(sc[i % sc.Length]));
        sSprinkle = P.Spr(64);
        P = new Pic(64, 64); P.Poly(StarPts(32, 31, 28, 12), Color.white); sTinyStar = P.Spr(64);
        P = new Pic(64, 64);
        P.RRect(29, 2, 35, 34, 3, Color.white);
        P.Ell(32, 42, 19, 19, Hex("#FF6F9C")); P.Ell(32, 42, 14, 14, Color.white); P.Ell(32, 42, 10, 10, Hex("#FF9FC0")); P.Ell(32, 42, 5, 5, Color.white);
        sLolli = P.Spr(64);

        // GUI textures
        P = new Pic(64, 64); P.RRect(0, 0, 64, 64, 22, Color.white); roundTex = P.Tex();
        P = new Pic(96, 96); P.Poly(StarPts(48, 46, 46, 20), Color.white); starTex = P.Tex();
    }
}
