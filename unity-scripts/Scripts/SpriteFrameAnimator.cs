using UnityEngine;

// 歩行シート（3列×N行のアトラス）を実行時に切り分けて表示する軽量アニメーター。
// Animator/AnimationClip も Sprite Editor での手作業分割も使わない。
// 8方向の行順：0=南(正面) 1=南東 2=東 3=北東 4=北(背面) 5=北西 6=西 7=南西。
// 数値と切り替えの挙動は lite 版（lite/index.html）に合わせている。
[RequireComponent(typeof(SpriteRenderer))]
public class SpriteFrameAnimator : MonoBehaviour
{
    const int Columns = 3;
    static readonly int[] WalkSeq = { 0, 1, 2, 1 };
    static readonly float[] StepLens = { 0.42f, 0.40f, 0.42f, 0.38f, 0.42f, 0.38f, 0.42f, 0.40f };
    static readonly float[] BobAmps = { 0.035f, 0.035f, 0.035f, 0.04f, 0.06f, 0.04f, 0.035f, 0.035f };

    [Header("シート")]
    [SerializeField] Texture2D sheet;
    [SerializeField] int rows = 8;               // nono は 8、クロガネは 3
    [SerializeField] float worldHeight = 1.18f;  // 1セルの高さ[m]（nono 1.18 / クロガネ 1.12）

    [Header("見た目の調整")]
    [SerializeField] float sideSlim = 0.9f;      // 東西の行だけ横幅を細く（8行シートのみ）
    [SerializeField] float turnHold = 0.15f;     // 向き切り替えの保留[秒]

    [Header("静止配置（PlayerController が無いキャラ）")]
    [SerializeField] int idleRow = 0;
    [SerializeField] float idleFps = 0f;         // 0 = 中間コマで静止

    SpriteRenderer sr;
    SpriteShadowCaster shadowCaster;
    Sprite[] frames; // 行優先（row * Columns + col）
    Vector3 baseScale;
    float baseY;
    int dirRow, pendRow;
    float pendTime, walkPhase;
    bool driven;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        shadowCaster = GetComponentInChildren<SpriteShadowCaster>();
        baseScale = transform.localScale;
        baseY = transform.localPosition.y;
        dirRow = pendRow = idleRow;
        if (sheet == null) { Debug.LogError($"{name}: 歩行シートが未設定です"); enabled = false; return; }
        BuildFrames();
    }

    void Start() { if (!driven) Show(dirRow, 1, 0f); }

    void BuildFrames()
    {
        float cw = sheet.width / (float)Columns;
        float ch = sheet.height / (float)rows;
        float ppu = ch / worldHeight;
        frames = new Sprite[rows * Columns];
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < Columns; c++)
            {
                // テクスチャ座標は下が原点なので、行は上下を入れ替える
                var rect = new Rect(c * cw, sheet.height - (r + 1) * ch, cw, ch);
                frames[r * Columns + c] = Sprite.Create(sheet, rect, new Vector2(0.5f, 0f), ppu, 0, SpriteMeshType.FullRect);
            }
    }

    // 地方の切り替え直後など、向きを指定する（行：0=南 1=南東 2=東 … 6=西）
    public void Face(int row)
    {
        dirRow = pendRow = Mathf.Clamp(row, 0, rows - 1);
        pendTime = 0f;
        if (frames != null) Show(dirRow, 1, 0f);
    }

    // PlayerController から毎フレーム呼ぶ。velocity は XZ 平面（x=右、y=奥）、moved は実移動距離。
    public void Tick(Vector2 velocity, float moved, float dt)
    {
        if (frames == null) return;
        driven = true;
        float speed = velocity.magnitude;
        if (speed <= 0.02f) { Show(dirRow, 1, 0f); return; }

        if (speed > 0.35f)
        {
            int want = RowFromVelocity(velocity);
            if (want == dirRow) pendTime = 0f;
            else if (want == pendRow)
            {
                pendTime += dt;
                if (pendTime > turnHold) { dirRow = want; pendTime = 0f; }
            }
            else { pendRow = want; pendTime = 0f; }
        }

        walkPhase += moved / StepLens[dirRow];
        if (speed > 0.25f)
        {
            // 南向きだけ：歩行コマの絵が左に振れているため、立ち絵のまま上下に弾ませる（応急処置。絵が直ったら戻す）
            int col = WalkSeq[Mathf.FloorToInt(walkPhase) % WalkSeq.Length];
            float bob = Mathf.Abs(Mathf.Sin(walkPhase * Mathf.PI)) * BobAmps[dirRow];
            Show(dirRow, col, bob);
        }
        else Show(dirRow, 1, 0f);
    }

    // 上下左右は広めに取る（右入力が少し上にずれただけで斜めに化けないように）
    static int RowFromVelocity(Vector2 v)
    {
        float ax = Mathf.Abs(v.x), ay = Mathf.Abs(v.y);
        if (ax > ay * 1.6f) return v.x > 0f ? 2 : 6;
        if (ay > ax * 1.6f) return v.y < 0f ? 0 : 4; // 手前(-Z)が南＝正面
        if (v.x > 0f) return v.y < 0f ? 1 : 3;
        return v.y < 0f ? 7 : 5;
    }

    void Update()
    {
        if (driven || idleFps <= 0f) return;
        int col = WalkSeq[Mathf.FloorToInt(Time.time * idleFps) % WalkSeq.Length];
        Show(idleRow, col, 0f);
    }

    void Show(int row, int col, float bob)
    {
        Sprite s = frames[row * Columns + col];
        sr.sprite = s;

        bool slim = rows == 8 && (row == 2 || row == 6);
        transform.localScale = new Vector3(baseScale.x * (slim ? sideSlim : 1f), baseScale.y, baseScale.z);
        Vector3 p = transform.localPosition;
        p.y = baseY + bob;
        transform.localPosition = p;

        if (shadowCaster != null) shadowCaster.SetFrame(s);
    }
}
