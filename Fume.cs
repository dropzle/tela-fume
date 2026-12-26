// Fumê - escurece a tela do Windows com o mesmo efeito dos banners de site.
// Compila com o compilador que já vem no Windows (veja compilar.bat).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("Fumê")]
[assembly: System.Reflection.AssemblyProduct("Fumê")]
[assembly: System.Reflection.AssemblyDescription("Escurecedor de tela")]
[assembly: System.Reflection.AssemblyVersion("1.4.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.4.0.0")]

static class Native
{
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll", SetLastError = true)] public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll")] public static extern bool UpdateLayeredWindow(IntPtr h, IntPtr tela, ref Ponto destino,
        ref Ponto tamanho, IntPtr dc, ref Ponto origem, int chave, ref Mistura m, int flags);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr o);

    [StructLayout(LayoutKind.Sequential)]
    public struct Ponto { public int X, Y; public Ponto(int x, int y) { X = x; Y = y; } }
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct Mistura { public byte Operacao, Flags, Alfa, Formato; }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern uint RegisterWindowMessage(string nome);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(int processo);

    public static readonly IntPtr TopMost = new IntPtr(-1);
    public const uint NoSizeMoveActivate = 0x0001 | 0x0002 | 0x0010;
}

// Um filtro pronto: nome, cor e intensidade sugerida.
class Filtro
{
    public string Nome; public Color Cor; public int Nivel;
    public Filtro(string nome, Color cor, int nivel) { Nome = nome; Cor = cor; Nivel = nivel; }
}

// Desenhos de textura. Cada um é um quadrado que se repete, feito só de pontos
// brancos, pretos ou vazios; a força vem da opacidade da janela.
static class Texturas
{
    public static readonly string[] Nomes = { "Nenhuma", "Papel", "Granulado", "Linhas de TV",
        "Tecido", "Pontinhos", "Grade", "Riscado", "Minha imagem..." };
    public const int Imagem = 8;
    const int Lado = 240;

    public static Bitmap Criar(int tipo)
    {
        Random sorte = new Random(7);
        Bitmap b = new Bitmap(Lado, Lado, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        double[,] fibra = tipo == 1 ? Manchas(sorte) : null;
        for (int y = 0; y < Lado; y++)
            for (int x = 0; x < Lado; x++)
            {
                int v = 0; // 1 = claro, -1 = escuro, 0 = vazio
                double a = sorte.NextDouble();
                switch (tipo)
                {
                    case 1: v = a < fibra[x, y] * 0.75 ? 1 : a > 0.45 + fibra[x, y] * 0.55 ? -1 : 0; break;
                    case 2: v = a < 0.28 ? 1 : a > 0.72 ? -1 : 0; break;
                    case 3: v = y % 4 == 0 ? 1 : y % 4 == 2 ? -1 : 0; break;
                    case 4:
                        bool deitado = (x / 4 + y / 4) % 2 == 0;
                        int fio = deitado ? y % 4 : x % 4;
                        v = fio == 0 ? -1 : fio == 2 && a < 0.8 ? 1 : 0; break;
                    case 5:
                        int px = x % 12 - 5, py = y % 12 - 5;
                        v = px * px + py * py <= 4 ? 1 : (px - 2) * (px - 2) + (py - 2) * (py - 2) <= 4 ? -1 : 0; break;
                    case 6: v = x % 24 == 0 || y % 24 == 0 ? 1 : x % 24 == 1 || y % 24 == 1 ? -1 : 0; break;
                    case 7: int d = (x + y) % 10; v = d < 2 ? 1 : d < 4 ? -1 : 0; break;
                }
                b.SetPixel(x, y, v > 0 ? Color.White : v < 0 ? Color.Black : Color.FromArgb(10, 0, 0, 0)); // vazio: praticamente invisível
            }
        return b;
    }

    // Manchas suaves que emendam nas bordas, para o papel.
    static double[,] Manchas(Random sorte)
    {
        const int Passo = 6, N = Lado / Passo;
        double[,] g = new double[N, N], r = new double[Lado, Lado];
        for (int i = 0; i < N; i++) for (int j = 0; j < N; j++) g[i, j] = sorte.NextDouble();
        for (int y = 0; y < Lado; y++)
            for (int x = 0; x < Lado; x++)
            {
                int i = x / Passo, j = y / Passo, i2 = (i + 1) % N, j2 = (j + 1) % N;
                double fx = x % Passo / (double)Passo, fy = y % Passo / (double)Passo;
                r[x, y] = (g[i, j] * (1 - fx) + g[i2, j] * fx) * (1 - fy)
                        + (g[i, j2] * (1 - fx) + g[i2, j2] * fx) * fy;
            }
        return r;
    }

    // Abre a imagem sem prender o arquivo. Devolve null se não der.
    public static Bitmap Abrir(string caminho)
    {
        try
        {
            if (string.IsNullOrEmpty(caminho) || !File.Exists(caminho)) return null;
            using (MemoryStream m = new MemoryStream(File.ReadAllBytes(caminho)))
            using (Image i = Image.FromStream(m))
            {
                Bitmap b = new Bitmap(i.Width, i.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(b)) g.DrawImage(i, 0, 0, i.Width, i.Height);
                return b;
            }
        }
        catch (Exception e)
        {
            if (e is ArgumentException || e is OutOfMemoryException || e is IOException
                || e is UnauthorizedAccessException || e is ExternalException) return null;
            throw;
        }
    }
}

// Película que cobre um monitor. Os cliques passam direto por ela.
class Pelicula : Form
{
    public Pelicula(Rectangle area)
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Bounds = area;
        TopMost = true;
        Opacity = 0;
    }
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams p = base.CreateParams;
            // LAYERED | TRANSPARENT | TOOLWINDOW | NOACTIVATE
            p.ExStyle |= 0x80000 | 0x20 | 0x80 | 0x8000000;
            return p;
        }
    }
}

// Camada da textura, com transparência própria em cada ponto. Também deixa os cliques passarem.
class Camada : Form
{
    IntPtr dc, bitmap, anterior;
    readonly Rectangle area;

    public Camada(Rectangle area)
    {
        this.area = area;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Bounds = area;
    }
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams p = base.CreateParams;
            // LAYERED | TRANSPARENT | TOOLWINDOW | NOACTIVATE | TOPMOST
            p.ExStyle |= 0x80000 | 0x20 | 0x80 | 0x8000000 | 0x8;
            return p;
        }
    }

    // Textura pronta se repete; imagem do usuário pequena também, e a grande cobre a tela.
    public void Desenhar(Bitmap desenho, bool doUsuario)
    {
        Limpar();
        if (desenho == null) return;
        int escala;
        using (Graphics t = CreateGraphics()) escala = Math.Max(1, (int)Math.Round(t.DpiX / 96));
        using (Bitmap tela = new Bitmap(area.Width, area.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
        {
            using (Graphics g = Graphics.FromImage(tela))
            {
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
                if (!doUsuario || (desenho.Width <= 512 && desenho.Height <= 512))
                {
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
                    int w = desenho.Width * escala, h = desenho.Height * escala;
                    for (int y = 0; y < area.Height; y += h)
                        for (int x = 0; x < area.Width; x += w)
                            g.DrawImage(desenho, new Rectangle(x, y, w, h));
                }
                else
                {
                    double f = Math.Max(area.Width / (double)desenho.Width, area.Height / (double)desenho.Height);
                    int w = (int)Math.Ceiling(desenho.Width * f), h = (int)Math.Ceiling(desenho.Height * f);
                    g.DrawImage(desenho, new Rectangle((area.Width - w) / 2, (area.Height - h) / 2, w, h));
                }
            }
            dc = Native.CreateCompatibleDC(IntPtr.Zero);
            bitmap = tela.GetHbitmap(Color.FromArgb(0));
            anterior = Native.SelectObject(dc, bitmap);
        }
    }

    public void Forca(double opacidade)
    {
        if (dc == IntPtr.Zero) return;
        Native.Ponto destino = new Native.Ponto(area.X, area.Y), origem = new Native.Ponto(0, 0);
        Native.Ponto tamanho = new Native.Ponto(area.Width, area.Height);
        Native.Mistura m = new Native.Mistura();
        m.Alfa = (byte)Math.Round(opacidade * 255);
        m.Formato = 1; // usa a transparência de cada ponto
        Native.UpdateLayeredWindow(Handle, IntPtr.Zero, ref destino, ref tamanho, dc, ref origem, 0, ref m, 2);
    }

    void Limpar()
    {
        if (dc == IntPtr.Zero) return;
        Native.SelectObject(dc, anterior);
        Native.DeleteObject(bitmap);
        Native.DeleteDC(dc);
        dc = IntPtr.Zero;
    }

    protected override void Dispose(bool disposing) { Limpar(); base.Dispose(disposing); }
}

// ---------- visual do painel ----------

static class Tema
{
    public static readonly Color Fundo = Color.FromArgb(244, 246, 249);
    public static readonly Color Cartao = Color.White;
    public static readonly Color Borda = Color.FromArgb(214, 221, 229);
    public static readonly Color Neutro = Color.FromArgb(226, 231, 238);
    public static readonly Color Texto = Color.FromArgb(27, 36, 48);
    public static readonly Color TextoSuave = Color.FromArgb(90, 102, 117);
    public static readonly Color Destaque = Color.FromArgb(28, 102, 214);
    public static readonly Color Papel = Color.FromArgb(236, 239, 243);

    public static GraphicsPath Redondo(RectangleF r, float raio)
    {
        float d = Math.Min(raio * 2, Math.Min(r.Width, r.Height));
        GraphicsPath g = new GraphicsPath();
        g.AddArc(r.X, r.Y, d, d, 180, 90);
        g.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        g.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        g.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        g.CloseFigure();
        return g;
    }

    public static void Caixa(Graphics g, RectangleF r, float raio, Color fundo, Color borda, float largura)
    {
        r.Inflate(-largura / 2, -largura / 2);
        using (GraphicsPath c = Redondo(r, raio))
        using (SolidBrush b = new SolidBrush(fundo))
        using (Pen p = new Pen(borda, largura))
        {
            g.FillPath(b, c);
            if (largura > 0) g.DrawPath(p, c);
        }
    }

    public static Color Misturar(Color a, Color b, double quanto)
    {
        return Color.FromArgb((int)(a.R + (b.R - a.R) * quanto),
            (int)(a.G + (b.G - a.G) * quanto), (int)(a.B + (b.B - a.B) * quanto));
    }

    public static Graphics Preparar(PaintEventArgs e, Control c, out float escala)
    {
        Graphics g = e.Graphics;
        g.Clear(c.Parent.BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        escala = g.DpiX / 96f;
        return g;
    }
}

// Chave de liga e desliga.
class Chave : CheckBox
{
    public bool PilulaDireita, TextoNaPonta;
    public Chave()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        AutoSize = false;
        Cursor = Cursors.Hand;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        float s; Graphics g = Tema.Preparar(e, this, out s);
        float w = 44 * s, h = 24 * s, x = PilulaDireita ? Width - w - 3 * s : 3 * s, y = (Height - h) / 2;
        Tema.Caixa(g, new RectangleF(x, y, w, h), h / 2, Checked ? Tema.Destaque : Tema.Cartao,
            Checked ? Tema.Destaque : Tema.TextoSuave, 1.5f * s);
        float d = 16 * s, bx = Checked ? x + w - d - 4 * s : x + 4 * s;
        using (SolidBrush b = new SolidBrush(Checked ? Color.White : Tema.TextoSuave))
            g.FillEllipse(b, bx, y + 4 * s, d, d);
        if (Focused && ShowFocusCues)
            using (GraphicsPath c = Tema.Redondo(new RectangleF(x - 2 * s, y - 2 * s, w + 4 * s, h + 4 * s), h))
            using (Pen p = new Pen(Tema.Texto, 1.5f * s)) g.DrawPath(p, c);
        int vao = (int)(w + 14 * s);
        Rectangle t = PilulaDireita ? new Rectangle(0, 0, Width - vao, Height) : new Rectangle(vao, 0, Width - vao, Height);
        TextRenderer.DrawText(g, Text, Font, t, Tema.Texto, TextFormatFlags.VerticalCenter
            | TextFormatFlags.NoPadding | (PilulaDireita && !TextoNaPonta ? TextFormatFlags.Right : TextFormatFlags.Left));
    }
}

// Bloco branco que agrupa os controles.
class Quadro : Panel
{
    public Quadro()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Tema.Cartao;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        float s; Graphics g = Tema.Preparar(e, this, out s);
        Tema.Caixa(g, new RectangleF(0, 0, Width, Height), 13 * s, Tema.Cartao, Tema.Borda, Math.Max(1, s));
    }
}

// Bolinha de cor ou quadradinho de textura.
class Amostra : RadioButton
{
    public Color Cor; public bool ArcoIris; public Bitmap Textura; public bool Foto;
    public event EventHandler Apontado;
    bool sobre;
    public bool Sobre { get { return sobre; } }

    public Amostra()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        AutoSize = false;
        Cursor = Cursors.Hand;
    }
    void Avisar(bool v) { sobre = v; Invalidate(); if (Apontado != null) Apontado(this, EventArgs.Empty); }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Avisar(true); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Avisar(false); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        float s; Graphics g = Tema.Preparar(e, this, out s);
        RectangleF fora = new RectangleF(1 * s, 1 * s, Width - 2 * s, Height - 2 * s);
        RectangleF r = new RectangleF(5 * s, 5 * s, Width - 10 * s, Height - 10 * s);
        bool redondo = Textura == null && !Foto;
        float raio = redondo ? 99 * s : 9 * s;
        bool foco = Focused && ShowFocusCues;
        if (Checked || sobre || foco)
            Tema.Caixa(g, fora, redondo ? 99 * s : 13 * s, Tema.Cartao,
                Checked ? Tema.Destaque : foco ? Tema.Texto : Tema.Borda, 2 * s);
        using (GraphicsPath c = Tema.Redondo(r, raio))
        {
            if (ArcoIris)
            {
                for (int i = 0; i < 60; i++)
                    using (SolidBrush b = new SolidBrush(Matiz(i / 60.0)))
                        g.FillPie(b, r.X, r.Y, r.Width, r.Height, i * 6 - 90, 7);
                RectangleF m = r; m.Inflate(-8 * s, -8 * s);
                using (SolidBrush b = new SolidBrush(Cor)) g.FillEllipse(b, m);
                using (Pen p = new Pen(Color.White, 2 * s)) g.DrawEllipse(p, m);
                return;
            }
            using (SolidBrush b = new SolidBrush(redondo ? Cor : Color.FromArgb(141, 150, 161))) g.FillPath(b, c);
            if (Textura != null)
                using (TextureBrush b = new TextureBrush(Textura)) { b.TranslateTransform(r.X, r.Y); b.ScaleTransform(s, s); g.FillPath(b, c); }
        }
        if (Foto)
        {
            using (SolidBrush b = new SolidBrush(Color.FromArgb(255, 226, 150))) g.FillEllipse(b, r.X + 21 * s, r.Y + 6 * s, 7 * s, 7 * s);
            g.FillPolygon(Brushes.White, new PointF[] { new PointF(r.X + 5 * s, r.Y + 27 * s), new PointF(r.X + 13 * s, r.Y + 13 * s),
                new PointF(r.X + 18 * s, r.Y + 21 * s), new PointF(r.X + 21 * s, r.Y + 17 * s), new PointF(r.X + 28 * s, r.Y + 27 * s) });
        }
    }
    static Color Matiz(double h)
    {
        double[] c = new double[3];
        for (int i = 0; i < 3; i++)
        {
            double d = Math.Abs((h * 6 + 6 - i * 2) % 6 - 3) - 1; // 0 a 1 em cada canal
            c[i] = 60 + 175 * Math.Max(0, Math.Min(1, d));
        }
        return Color.FromArgb((int)c[0], (int)c[1], (int)c[2]);
    }
}

class Botao : Button
{
    bool sobre;
    public bool Principal;
    public Botao()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand;
    }
    protected override void OnMouseEnter(EventArgs e) { sobre = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { sobre = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        float s; Graphics g = Tema.Preparar(e, this, out s);
        Color f = Principal ? Tema.Destaque : Tema.Neutro;
        if (sobre) f = Tema.Misturar(f, Color.Black, 0.1);
        Tema.Caixa(g, new RectangleF(0, 0, Width, Height), 9 * s, f, Focused && ShowFocusCues ? Tema.Texto : f, 2 * s);
        TextRenderer.DrawText(g, Text, Font, ClientRectangle, Principal ? Color.White : Tema.Texto,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}

// Desenho com o antes e o depois. Usa a mesma conta da tela de verdade.
class Previa : Control
{
    public Color Cor = Color.Black; public int Nivel; public int Forca;
    public Bitmap Textura; public bool ImagemInteira;

    public Previa()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        TabStop = false;
        AccessibleRole = AccessibleRole.Graphic;
        AccessibleName = "Prévia da tela sem efeito e com efeito";
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        float s; Graphics g = Tema.Preparar(e, this, out s);
        using (Bitmap b = new Bitmap(Width, Height))
        {
            using (Graphics t = Graphics.FromImage(b)) { t.SmoothingMode = SmoothingMode.AntiAlias; Compor(t, s); }
            using (TextureBrush p = new TextureBrush(b))
            using (GraphicsPath c = Tema.Redondo(new RectangleF(0, 0, Width, Height), 13 * s)) g.FillPath(p, c);
        }
    }

    static PointF P(float x, float y) { return new PointF(x, y); }

    void Compor(Graphics g, float s)
    {
        // Paisagem com uma janela aberta, desenhada numa base de 430 x 242.
        GraphicsState antes = g.Save();
        g.ScaleTransform(Width / 430f, Height / 242f);
        using (LinearGradientBrush ceu = new LinearGradientBrush(new RectangleF(-1, -1, 432, 200),
            Color.FromArgb(143, 208, 240), Color.FromArgb(251, 227, 191), LinearGradientMode.Vertical)) g.FillRectangle(ceu, 0, 0, 430, 242);
        using (SolidBrush b = new SolidBrush(Color.FromArgb(255, 243, 201))) g.FillEllipse(b, 340, 32, 44, 44);
        using (SolidBrush b = new SolidBrush(Color.FromArgb(95, 158, 168)))
            g.FillPolygon(b, new PointF[] { P(0, 168), P(74, 104), P(140, 160), P(222, 80), P(312, 164), P(370, 122), P(430, 162), P(430, 242), P(0, 242) });
        using (SolidBrush b = new SolidBrush(Color.FromArgb(63, 125, 90)))
            g.FillClosedCurve(b, new PointF[] { P(-60, 260), P(-20, 206), P(110, 178), P(230, 194), P(340, 190), P(450, 176), P(490, 260) });
        Tema.Caixa(g, new RectangleF(107, 40, 216, 146), 7, Color.White, Color.White, 0);
        Tema.Caixa(g, new RectangleF(107, 40, 216, 18), 7, Color.FromArgb(218, 224, 231), Color.White, 0);
        using (SolidBrush b = new SolidBrush(Color.FromArgb(218, 224, 231))) g.FillRectangle(b, 107, 49, 216, 9);
        Tema.Caixa(g, new RectangleF(121, 70, 76, 50), 4, Color.FromArgb(233, 138, 91), Color.White, 0);
        float[,] linhas = { { 208, 72, 102 }, { 208, 86, 82 }, { 208, 100, 94 }, { 121, 132, 188 }, { 121, 146, 172 }, { 121, 160, 126 } };
        for (int i = 0; i < 6; i++)
            Tema.Caixa(g, new RectangleF(linhas[i, 0], linhas[i, 1], linhas[i, 2], 6), 3, Color.FromArgb(142, 153, 164), Color.White, 0);
        using (SolidBrush b = new SolidBrush(Color.FromArgb(32, 48, 58))) g.FillRectangle(b, 0, 230, 430, 12);
        g.Restore(antes);

        // Lado direito: escurecimento e textura.
        int meio = Width / 2;
        Rectangle lado = new Rectangle(meio, 0, Width - meio, Height);
        g.SetClip(lado);
        using (SolidBrush b = new SolidBrush(Color.FromArgb((int)Math.Round(Nivel * 2.55), Cor))) g.FillRectangle(b, lado);
        if (Textura != null && Forca > 0)
            using (System.Drawing.Imaging.ImageAttributes a = new System.Drawing.Imaging.ImageAttributes())
            {
                System.Drawing.Imaging.ColorMatrix m = new System.Drawing.Imaging.ColorMatrix();
                m.Matrix33 = Forca / 100f;
                a.SetColorMatrix(m);
                int w = Textura.Width, h = Textura.Height;
                if (ImagemInteira && (w > 512 || h > 512))
                {
                    double f = Math.Max(Width / (double)w, Height / (double)h);
                    int lw = (int)Math.Ceiling(w * f), lh = (int)Math.Ceiling(h * f);
                    g.DrawImage(Textura, new Rectangle((Width - lw) / 2, (Height - lh) / 2, lw, lh), 0, 0, w, h, GraphicsUnit.Pixel, a);
                }
                else
                {
                    int e = Math.Max(1, (int)Math.Round(s));
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    for (int y = 0; y < Height; y += h * e)
                        for (int x = meio; x < Width; x += w * e)
                            g.DrawImage(Textura, new Rectangle(x, y, w * e, h * e), 0, 0, w, h, GraphicsUnit.Pixel, a);
                    g.PixelOffsetMode = PixelOffsetMode.Default;
                }
            }
        g.ResetClip();
        using (SolidBrush b = new SolidBrush(Color.White)) g.FillRectangle(b, meio - 1.5f * s, 0, 3 * s, Height);
        Etiqueta(g, s, "Sem efeito", 12 * s);
        Etiqueta(g, s, "Com efeito", Width - 96 * s);
    }

    void Etiqueta(Graphics g, float s, string texto, float x)
    {
        RectangleF r = new RectangleF(x, Height - 46 * s, 84 * s, 24 * s);
        Tema.Caixa(g, r, 7 * s, Color.White, Color.White, 0);
        TextRenderer.DrawText(g, texto, Font, Rectangle.Round(r), Tema.Texto, Color.White,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }
}

// Barra com o ponteirinho. Aceita mouse, rodinha e setas do teclado.
class Deslizador : Control
{
    public int Maximo = 100;
    public Color Fim = Color.Empty; // com cor: a barra mostra a tela clara virando essa cor
    public int[] Marcas = new int[0]; // pontinhos de guia, discretos, na própria linha
    public event EventHandler Mudou;
    int valor;

    public Deslizador()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Selectable
            | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        TabStop = true;
        Cursor = Cursors.Hand;
        AccessibleRole = AccessibleRole.Slider;
    }
    public int Valor
    {
        get { return valor; }
        set
        {
            int v = Math.Max(0, Math.Min(Maximo, value));
            if (v == valor) return;
            valor = v;
            Invalidate();
            if (Mudou != null) Mudou(this, EventArgs.Empty);
        }
    }
    float Margem { get { return Height * 0.36f; } }
    float Posicao(int v) { return Margem + (Width - 2 * Margem) * v / Maximo; }
    int inicio; bool arrastando;
    void Apontar(int x) { Valor = (int)Math.Round((x - Margem) / (Width - 2 * Margem) * Maximo); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        Focus();
        inicio = e.X;
        arrastando = false;
        // Clicar em cima de um pontinho vai exatamente para ele.
        foreach (int m in Marcas)
            if (Math.Abs(e.X - Posicao(m)) <= Height * 0.17f) { Valor = m; return; }
        Apontar(e.X);
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (e.Button != MouseButtons.Left) return;
        if (Math.Abs(e.X - inicio) > Height * 0.1f) arrastando = true; // ignora tremidas do clique
        if (arrastando) Apontar(e.X);
    }
    protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); Valor += e.Delta > 0 ? 2 : -2; }
    protected override bool IsInputKey(Keys k)
    {
        return k == Keys.Left || k == Keys.Right || k == Keys.Up || k == Keys.Down || base.IsInputKey(k);
    }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Modifiers != Keys.None) return;
        if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Down) Valor--;
        else if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Up) Valor++;
        else if (e.KeyCode == Keys.PageDown) Valor -= 10;
        else if (e.KeyCode == Keys.PageUp) Valor += 10;
        else if (e.KeyCode == Keys.Home) Valor = 0;
        else if (e.KeyCode == Keys.End) Valor = Maximo;
    }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        float s; Graphics g = Tema.Preparar(e, this, out s);
        float h = (Fim != Color.Empty ? 11 : 8) * s, y = (Height - h) / 2, x = Posicao(valor);
        RectangleF trilho = new RectangleF(Margem - h / 2, y, Width - 2 * Margem + h, h);
        Tema.Caixa(g, trilho, h / 2, Tema.Neutro, Tema.Borda, Math.Max(1, s));
        RectangleF dentro = trilho; dentro.Inflate(-s, -s);
        if (Enabled && Fim != Color.Empty)
        {
            RectangleF area = dentro; area.Inflate(1, 1);
            using (GraphicsPath c = Tema.Redondo(dentro, h))
            using (LinearGradientBrush b = new LinearGradientBrush(area, Tema.Papel,
                Tema.Misturar(Tema.Papel, Fim, Maximo / 100.0), LinearGradientMode.Horizontal))
                g.FillPath(b, c);
        }
        else if (Enabled && valor > 0)
        {
            dentro.Width = x - dentro.X;
            using (GraphicsPath c = Tema.Redondo(dentro, h))
            using (SolidBrush b = new SolidBrush(Tema.Destaque)) g.FillPath(b, c);
        }
        float p = 3 * s;
        foreach (int m in Marcas)
        {
            Color linha = Tema.Misturar(Tema.Papel, Fim, m / 100.0);
            bool claro = linha.R * 299 + linha.G * 587 + linha.B * 114 > 165000;
            using (SolidBrush b = new SolidBrush(Color.FromArgb(claro ? 90 : 125, claro ? Tema.Texto : Color.White)))
                g.FillEllipse(b, Posicao(m) - p / 2, (Height - p) / 2, p, p);
        }
        float d = (Fim != Color.Empty ? 24 : 20) * s;
        RectangleF bola = new RectangleF(x - d / 2, (Height - d) / 2, d, d);
        using (SolidBrush b = new SolidBrush(Enabled ? Tema.Destaque : Color.FromArgb(176, 186, 198))) g.FillEllipse(b, bola);
        bola.Inflate(-d * (Focused ? 0.32f : 0.25f), -d * (Focused ? 0.32f : 0.25f));
        using (SolidBrush b = new SolidBrush(Color.White)) g.FillEllipse(b, bola);
    }
}

// Campo para digitar a porcentagem. Vale na hora, sem precisar de Enter.
class Numero : Control
{
    public readonly TextBox Campo = new TextBox();
    public int Maximo = 99;
    public event EventHandler Mudou;
    int valor;
    bool interno;

    public Numero()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Campo.BorderStyle = BorderStyle.None;
        Campo.BackColor = Tema.Fundo;
        Campo.ForeColor = Tema.Texto;
        Campo.TextAlign = HorizontalAlignment.Right;
        Campo.MaxLength = 2;
        Campo.Text = "0";
        Campo.KeyPress += delegate(object o, KeyPressEventArgs e)
        {
            if (e.KeyChar == (char)13) { Campo.Text = valor.ToString(); Campo.SelectAll(); e.Handled = true; }
            else if (!char.IsControl(e.KeyChar) && !(e.KeyChar >= '0' && e.KeyChar <= '9')) e.Handled = true;
        };
        Campo.TextChanged += delegate
        {
            int v;
            if (interno || !int.TryParse(Campo.Text, out v)) return;
            valor = Math.Max(0, Math.Min(Maximo, v));
            if (valor != v) Escrever();
            if (Mudou != null) Mudou(this, EventArgs.Empty);
        };
        Campo.Click += delegate { if (Campo.SelectionLength == 0) Campo.SelectAll(); };
        Campo.GotFocus += delegate { Invalidate(); };
        Campo.LostFocus += delegate { Escrever(); Invalidate(); };
        Click += delegate { if (Campo.Enabled) { Campo.Focus(); Campo.SelectAll(); } };
        Controls.Add(Campo);
    }
    public int Valor
    {
        get { return valor; }
        set { if (value == valor) return; valor = value; Escrever(); }
    }
    public bool Ativo
    {
        set
        {
            Campo.ReadOnly = !value;
            Campo.TabStop = value;
            Campo.BackColor = Tema.Fundo;
            Campo.ForeColor = value ? Tema.Texto : Tema.TextoSuave;
        }
    }
    void Escrever()
    {
        interno = true;
        Campo.Text = valor.ToString();
        Campo.SelectionStart = Campo.Text.Length;
        interno = false;
    }
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        Campo.Width = Width / 2;
        Campo.Location = new Point(Width / 10, (Height - Campo.Height) / 2);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        float s; Graphics g = Tema.Preparar(e, this, out s);
        Tema.Caixa(g, new RectangleF(0, 0, Width, Height), 8 * s, Tema.Fundo,
            Campo.Focused ? Tema.Destaque : Tema.Borda, 1.5f * s);
        TextRenderer.DrawText(g, "%", Font, new Rectangle(Campo.Right, 0, Width - Campo.Right - (int)(6 * s), Height),
            Tema.TextoSuave, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
    }
}

class Painel : Form
{
    // Máximo de 90%: a tela nunca fica totalmente preta.
    const int Maximo = 90;
    const int Personalizada = 8;

    static readonly Filtro[] Filtros =
    {
        new Filtro("Fumê (padrão)",  Color.Black,                    60),
        new Filtro("Luz quente",     Color.FromArgb(255, 147, 41),   25),
        new Filtro("Âmbar",          Color.FromArgb(255, 100, 0),    35),
        new Filtro("Vermelho noite", Color.FromArgb(150, 0, 0),      45),
        new Filtro("Sépia",          Color.FromArgb(112, 66, 20),    35),
        new Filtro("Verde suave",    Color.FromArgb(40, 110, 60),    30),
        new Filtro("Azul frio",      Color.FromArgb(30, 80, 170),    30),
        new Filtro("Cinza névoa",    Color.FromArgb(128, 128, 128),  45),
        new Filtro("Minha cor...",   Color.FromArgb(90, 40, 120),    40),
    };

    readonly List<Pelicula> peliculas = new List<Pelicula>();
    readonly List<Amostra> botoes = new List<Amostra>();
    readonly System.Windows.Forms.Timer animacao = new System.Windows.Forms.Timer();
    readonly System.Windows.Forms.Timer manterNaFrente = new System.Windows.Forms.Timer();
    readonly NotifyIcon bandeja = new NotifyIcon();
    readonly Deslizador barra = new Deslizador();
    readonly Numero numero = new Numero();
    readonly Chave ligar = new Chave();
    readonly Chave suave = new Chave();
    readonly Label atalhos = new Label();
    readonly Label nomeFiltro = new Label(), nomeTextura = new Label();
    readonly Chave iniciar = new Chave();
    readonly Botao trocar = new Botao(), padrao = new Botao(), sair = new Botao();
    Quadro quadroNivel, quadroFiltro, quadroTextura;
    bool comPrevia = true;
    float zoom = 1;
    // Aberto pelo Windows ao ligar o computador: fica só perto do relógio.
    readonly bool oculto;
    bool ligadoAntes = true, inicioDecidido = false;
    static readonly uint MsgAbrir = Native.RegisterWindowMessage("FumeAbrirPainel");
    readonly Previa previa = new Previa();

    // Texturas ficam numa segunda camada, com força própria.
    const int MaximoTextura = 50, TexturaPadrao = 12;
    readonly List<Camada> camadas = new List<Camada>();
    readonly List<Amostra> botoesTextura = new List<Amostra>();
    readonly Deslizador barraTextura = new Deslizador();
    readonly Numero numeroTextura = new Numero();
    int textura = 0, forca = TexturaPadrao;
    string caminhoImagem = "";
    Bitmap desenhoAtual;
    double texturaAtual = 0;

    int filtro = 0, nivel = 60;
    Color cor = Color.Black, corPropria = Color.FromArgb(90, 40, 120);
    double opacidadeAtual = 0;
    bool mudou = false, atualizando = false, saindo = false, avisouBandeja = false;

    static string Arquivo
    {
        get
        {
            return Path.Combine(Path.Combine(Environment.GetFolderPath(
                Environment.SpecialFolder.ApplicationData), "Fume"), "config.txt");
        }
    }

    public Painel(bool oculto)
    {
        this.oculto = oculto;
        Text = "Fumê";
        Font = new Font("Segoe UI", 9.75f);
        AutoScaleMode = AutoScaleMode.None; // a escala é aplicada logo abaixo
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Tema.Fundo;
        ForeColor = Tema.Texto;
        TopMost = true;
        Icon = LerIcone(SystemInformation.IconSize);

        SuspendLayout();
        MontarTela();
        ResumeLayout(false);
        // Acompanha o zoom do Windows (125%, 150%...).
        using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) zoom = g.DpiX / 96f;
        if (zoom != 1) Scale(new SizeF(zoom, zoom));

        Carregar();
        PrepararInicio();
        Arrumar();
        MontarBandeja();
        CriarPeliculas();
        TrocarDesenho();
        Sincronizar();

        animacao.Interval = 15;
        animacao.Tick += delegate { PassoDaAnimacao(); };
        manterNaFrente.Interval = 1000;
        manterNaFrente.Tick += delegate { OrganizarJanelas(); if (mudou) Salvar(); };
        manterNaFrente.Start();

        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += TelaMudou;
        Load += delegate { CenterToScreen(); };
        Shown += delegate { if (!oculto) ligar.Checked = true; };
    }

    void MontarTela()
    {
        Controls.Add(Rotulo("Fumê", 20, 8, 94, 42, 19f));
        ligar.PilulaDireita = true;
        ligar.Font = new Font("Segoe UI Semibold", 10.5f);
        ligar.CheckedChanged += delegate { PintarLigar(); Animar(); mudou = true; };
        PintarLigar();
        Controls.Add(ligar);

        trocar.Font = new Font("Segoe UI", 9f);
        trocar.Click += delegate { comPrevia = !comPrevia; mudou = true; Arrumar(); CenterToScreen(); };
        Controls.Add(trocar);

        previa.Font = new Font("Segoe UI Semibold", 9f);
        Controls.Add(previa);

        const int largura = 422;
        Quadro q = quadroNivel = NovoQuadro(102);
        q.Controls.Add(Rotulo("Escurecimento", 15, 16, 200, 30, 10.5f));
        Ajuste(q, "Escurecimento", barra, numero, Maximo);
        numero.Font = new Font("Segoe UI Semibold", 17f);
        numero.SetBounds(largura - 18 - 98, 12, 98, 42);
        barra.Marcas = new int[] { 40, 60 };
        barra.SetBounds(10, 62, largura - 20, 30);
        barra.Mudou += delegate { if (!atualizando) MudarNivel(barra.Valor); };
        numero.Mudou += delegate { if (!atualizando) MudarNivel(numero.Valor); };

        q = quadroFiltro = NovoQuadro(104);
        Cabecalho(q, "Filtro de luz", nomeFiltro);
        for (int i = 0; i < Filtros.Length; i++)
        {
            int indice = i;
            Amostra b = NovaAmostra(q, i, Filtros[i].Nome);
            b.Cor = Filtros[i].Cor;
            b.ArcoIris = i == Personalizada;
            b.Click += delegate { EscolherFiltro(indice); };
            b.Apontado += delegate { MostrarNomes(); };
            botoes.Add(b);
        }

        q = quadroTextura = NovoQuadro(148);
        Cabecalho(q, "Textura", nomeTextura);
        for (int i = 0; i < Texturas.Nomes.Length; i++)
        {
            int indice = i;
            Amostra b = NovaAmostra(q, i, Texturas.Nomes[i]);
            b.Foto = i == Texturas.Imagem;
            if (!b.Foto) b.Textura = MiniaturaTextura(i);
            b.Click += delegate { EscolherTextura(indice); };
            b.Apontado += delegate { MostrarNomes(); };
            botoesTextura.Add(b);
        }
        Label forcaRotulo = Rotulo("Força", 15, 102, 50, 30, 9.75f);
        forcaRotulo.Font = new Font("Segoe UI", 9.75f);
        forcaRotulo.ForeColor = Tema.TextoSuave;
        q.Controls.Add(forcaRotulo);
        Ajuste(q, "Força da textura", barraTextura, numeroTextura, MaximoTextura);
        numeroTextura.Font = new Font("Segoe UI Semibold", 10.5f);
        numeroTextura.SetBounds(422 - 18 - 66, 102, 66, 30);
        barraTextura.SetBounds(66, 104, 262, 26);
        barraTextura.Mudou += delegate { if (!atualizando) MudarForca(barraTextura.Valor); };
        numeroTextura.Mudou += delegate { if (!atualizando) MudarForca(numeroTextura.Valor); };

        iniciar.PilulaDireita = iniciar.TextoNaPonta = true;
        iniciar.Text = "Iniciar com o Windows";
        iniciar.CheckedChanged += delegate { if (!atualizando) MudarInicio(iniciar.Checked); };
        Controls.Add(iniciar);

        suave.PilulaDireita = suave.TextoNaPonta = true;
        suave.Text = "Escurecer aos poucos";
        suave.Checked = true;
        suave.CheckedChanged += delegate { mudou = true; };
        Controls.Add(suave);

        PrepararBotao(padrao, "Voltar ao padrão", true, delegate { VoltarAoPadrao(); });
        PrepararBotao(sair, "Sair do programa", false, delegate { Sair(); });

        atalhos.ForeColor = Tema.TextoSuave;
        atalhos.Font = new Font("Segoe UI", 8.5f);
        atalhos.Text = "Ctrl+Alt+F liga e desliga. Ctrl+Alt+Page Up ou Page Down ajusta.";
        Controls.Add(atalhos);
    }

    // Com prévia: resultado à esquerda e escolhas à direita. Sem: tudo numa coluna.
    void Arrumar()
    {
        int x = comPrevia ? 470 : 24, y = comPrevia ? 58 : 172;
        SuspendLayout();
        trocar.Text = comPrevia ? "Esconder prévia" : "Mostrar prévia";
        previa.Visible = comPrevia;
        Por(trocar, 118, 16, 120, 28);
        Por(ligar, x + 292, 12, 133, 36);
        Por(previa, 24, 58, 422, 270);
        Por(quadroNivel, 24, comPrevia ? 340 : 58, 422, 102);
        Por(quadroFiltro, x, y, 422, 104);
        Por(quadroTextura, x, y + 116, 422, 148);
        Por(iniciar, x, y + 270, 425, 32);
        Por(suave, x, y + 303, 425, 32);
        Por(padrao, x, y + 344, 206, 40);
        Por(sair, x + 216, y + 344, 206, 40);
        Por(atalhos, 21, y + 395, 430, 20);
        ClientSize = new Size((int)((x + 446) * zoom), (int)((y + 426) * zoom));
        ResumeLayout(true);
    }

    void Por(Control c, int x, int y, int l, int a)
    {
        c.SetBounds((int)(x * zoom), (int)(y * zoom), (int)(l * zoom), (int)(a * zoom));
    }

    Quadro NovoQuadro(int altura)
    {
        Quadro q = new Quadro();
        q.SetBounds(0, 0, 422, altura);
        Controls.Add(q);
        return q;
    }

    static void Ajuste(Quadro q, string nome, Deslizador d, Numero n, int maximo)
    {
        d.Maximo = n.Maximo = maximo;
        d.AccessibleName = nome;
        n.Campo.AccessibleName = nome + " em porcentagem";
        q.Controls.Add(d);
        q.Controls.Add(n);
    }

    static void Cabecalho(Quadro q, string titulo, Label nome)
    {
        q.Controls.Add(Rotulo(titulo, 15, 12, 150, 26, 10.5f));
        nome.ForeColor = Tema.TextoSuave;
        nome.TextAlign = ContentAlignment.MiddleRight;
        nome.SetBounds(207, 12, 200, 26);
        q.Controls.Add(nome);
    }

    static Amostra NovaAmostra(Quadro q, int i, string nome)
    {
        Amostra b = new Amostra();
        b.Text = nome;
        b.SetBounds((int)(13 + 43.75 * i), 46, 45, 45);
        q.Controls.Add(b);
        return b;
    }

    void PrepararBotao(Botao b, string texto, bool principal, EventHandler acao)
    {
        b.Text = texto;
        b.Principal = principal;
        b.Font = new Font("Segoe UI Semibold", 9.75f);
        b.Click += acao;
        Controls.Add(b);
    }

    // ---------- iniciar com o Windows ----------

    const string ChaveInicio = @"Software\Microsoft\Windows\CurrentVersion\Run";

    // Aberto de dentro do ZIP, o programa roda numa pasta temporária que o Windows apaga.
    static bool PastaTemporaria()
    {
        return Application.ExecutablePath.StartsWith(Path.GetTempPath(), StringComparison.OrdinalIgnoreCase);
    }

    void PrepararInicio()
    {
        bool ativo = LerInicio();
        if (!PastaTemporaria())
        {
            if (!inicioDecidido) ativo = true;  // primeira vez: liga por padrão
            if (ativo) ativo = GravarInicio(true); // atualiza o caminho se a pasta mudou
            inicioDecidido = true;
            mudou = true;
        }
        atualizando = true;
        iniciar.Checked = ativo;
        atualizando = false;
    }

    void MudarInicio(bool ligado)
    {
        string erro = null;
        if (ligado && PastaTemporaria())
            erro = "O Fumê está aberto de dentro do ZIP. Extraia a pasta ou use o instalador e tente de novo.";
        else if (!GravarInicio(ligado))
            erro = "O Windows não deixou mudar essa opção.";
        if (erro == null) return;
        MessageBox.Show(this, erro, "Fumê");
        atualizando = true;
        iniciar.Checked = !ligado;
        atualizando = false;
    }

    static bool LerInicio()
    {
        try
        {
            using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(ChaveInicio))
                return k != null && k.GetValue("Fume") != null;
        }
        catch (System.Security.SecurityException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    static bool GravarInicio(bool ligado)
    {
        try
        {
            using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(ChaveInicio))
            {
                if (ligado) k.SetValue("Fume", "\"" + Application.ExecutablePath + "\" /inicio");
                else k.DeleteValue("Fume", false);
            }
            return true;
        }
        catch (System.Security.SecurityException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
        catch (IOException) { return false; }
    }

    // Ao iniciar com o Windows, cria a janela sem mostrar.
    protected override void SetVisibleCore(bool visivel)
    {
        if (oculto && !IsHandleCreated)
        {
            CreateHandle();
            BeginInvoke((MethodInvoker)delegate { ligar.Checked = ligadoAntes; });
            visivel = false;
        }
        base.SetVisibleCore(visivel);
    }

    // Mostra o nome da opção sob o mouse; sem mouse, o da escolhida.
    void MostrarNomes()
    {
        nomeFiltro.Text = Filtros[Apontada(botoes, filtro)].Nome;
        nomeTextura.Text = Texturas.Nomes[Apontada(botoesTextura, textura)];
    }

    static int Apontada(List<Amostra> lista, int escolhida)
    {
        for (int i = 0; i < lista.Count; i++) if (lista[i].Sobre) return i;
        return escolhida;
    }

    static Bitmap MiniaturaTextura(int tipo)
    {
        if (tipo == 0) return new Bitmap(35, 35);
        Bitmap b = new Bitmap(36, 36);
        using (Bitmap t = Texturas.Criar(tipo))
        using (Graphics g = Graphics.FromImage(b))
        using (System.Drawing.Imaging.ImageAttributes a = new System.Drawing.Imaging.ImageAttributes())
        {
            System.Drawing.Imaging.ColorMatrix m = new System.Drawing.Imaging.ColorMatrix();
            m.Matrix33 = 0.45f;
            a.SetColorMatrix(m);
            g.DrawImage(t, new Rectangle(0, 0, 36, 36), 0, 0, 36, 36, GraphicsUnit.Pixel, a);
        }
        return b;
    }

    void EscolherTextura(int i)
    {
        if (i == Texturas.Imagem)
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Title = "Escolha a imagem";
                d.Filter = "Imagens|*.png;*.jpg;*.jpeg;*.bmp;*.gif";
                if (d.ShowDialog(this) != DialogResult.OK) { Sincronizar(); return; }
                using (Bitmap teste = Texturas.Abrir(d.FileName))
                    if (teste == null)
                    {
                        MessageBox.Show(this, "Não consegui abrir essa imagem. Tente um arquivo PNG ou JPG.", "Fumê");
                        Sincronizar();
                        return;
                    }
                caminhoImagem = d.FileName;
            }
        }
        textura = i;
        if (forca == 0) forca = TexturaPadrao;
        TrocarDesenho();
        Sincronizar();
        texturaAtual = AlvoTextura();
        AplicarOpacidade();
    }

    void MudarForca(int valor)
    {
        forca = Math.Max(0, Math.Min(MaximoTextura, valor));
        Sincronizar();
        texturaAtual = AlvoTextura();
        AplicarOpacidade();
    }

    double AlvoTextura() { return ligar.Checked && textura > 0 ? forca / 100.0 : 0; }

    void TrocarDesenho()
    {
        Bitmap novo = textura == 0 ? null
            : textura == Texturas.Imagem ? Texturas.Abrir(caminhoImagem) : Texturas.Criar(textura);
        if (novo == null) textura = 0; // imagem apagada ou movida
        foreach (Camada p in camadas) p.Desenhar(novo, textura == Texturas.Imagem);
        if (desenhoAtual != null) desenhoAtual.Dispose();
        desenhoAtual = novo;
    }

    static Label Rotulo(string texto, int x, int y, int largura, int altura, float tamanho)
    {
        Label l = new Label();
        l.Text = texto;
        l.ForeColor = Tema.Texto;
        l.Font = new Font("Segoe UI Semibold", tamanho);
        l.TextAlign = ContentAlignment.MiddleLeft;
        l.SetBounds(x, y, largura, altura);
        return l;
    }

    void PintarLigar() { ligar.Text = ligar.Checked ? "Ligado" : "Desligado"; }

    // ---------- comandos ----------

    void MudarNivel(int valor)
    {
        nivel = Math.Max(0, Math.Min(Maximo, valor));
        Sincronizar();
        opacidadeAtual = ligar.Checked ? nivel / 100.0 : opacidadeAtual;
        AplicarOpacidade();
    }

    void EscolherFiltro(int i)
    {
        if (i == Personalizada)
        {
            using (ColorDialog d = new ColorDialog())
            {
                d.FullOpen = true;
                d.Color = corPropria;
                if (d.ShowDialog(this) != DialogResult.OK) { Sincronizar(); return; }
                corPropria = d.Color;
            }
        }
        filtro = i;
        nivel = Filtros[i].Nivel;
        Sincronizar();
        Animar();
    }

    void VoltarAoPadrao()
    {
        filtro = 0;
        nivel = Filtros[0].Nivel;
        suave.Checked = true;
        textura = 0;
        forca = TexturaPadrao;
        TrocarDesenho();
        Sincronizar();
        ligar.Checked = true;
        Animar();
    }

    // Deixa barra, número, botões e cor da película iguais ao estado atual.
    void Sincronizar()
    {
        mudou = true; // salvo no próximo segundo
        atualizando = true;
        barra.Valor = nivel;
        numero.Valor = nivel;
        barraTextura.Valor = forca;
        numeroTextura.Valor = forca;
        barraTextura.Enabled = textura > 0;
        numeroTextura.Ativo = textura > 0;
        for (int i = 0; i < botoesTextura.Count; i++) botoesTextura[i].Checked = i == textura;
        for (int i = 0; i < botoes.Count; i++) botoes[i].Checked = i == filtro;
        botoes[Personalizada].Cor = corPropria;
        botoes[Personalizada].Invalidate();
        MostrarNomes();
        cor = filtro == Personalizada ? corPropria : Filtros[filtro].Cor;
        barra.Fim = cor;
        barra.Invalidate();
        previa.Cor = cor;
        previa.Nivel = nivel;
        previa.Textura = desenhoAtual;
        previa.ImagemInteira = textura == Texturas.Imagem;
        previa.Forca = forca;
        previa.Invalidate();
        foreach (Pelicula p in peliculas) p.BackColor = cor;
        atualizando = false;
    }

    // ---------- película ----------

    void CriarPeliculas()
    {
        foreach (Pelicula p in peliculas) { p.Close(); p.Dispose(); }
        peliculas.Clear();
        foreach (Camada p in camadas) { p.Close(); p.Dispose(); }
        camadas.Clear();
        foreach (Screen s in Screen.AllScreens)
        {
            Pelicula p = new Pelicula(s.Bounds);
            p.BackColor = cor;
            peliculas.Add(p);
            Camada c = new Camada(s.Bounds);
            c.Desenhar(desenhoAtual, textura == Texturas.Imagem);
            camadas.Add(c);
        }
        AplicarOpacidade();
    }

    void TelaMudou(object o, EventArgs e)
    {
        if (!saindo && IsHandleCreated) BeginInvoke((MethodInvoker)CriarPeliculas);
    }

    void Animar() { animacao.Start(); }

    void PassoDaAnimacao()
    {
        double passo = suave.Checked ? 0.04 : 1;
        opacidadeAtual = Aproximar(opacidadeAtual, ligar.Checked ? nivel / 100.0 : 0, passo);
        texturaAtual = Aproximar(texturaAtual, AlvoTextura(), passo);
        if (opacidadeAtual == (ligar.Checked ? nivel / 100.0 : 0) && texturaAtual == AlvoTextura())
            animacao.Stop();
        AplicarOpacidade();
    }

    static double Aproximar(double atual, double alvo, double passo)
    {
        if (Math.Abs(alvo - atual) <= passo) return alvo;
        return atual + (alvo > atual ? passo : -passo);
    }

    void AplicarOpacidade()
    {
        bool apareceu = false;
        foreach (Pelicula p in peliculas)
        {
            p.Opacity = opacidadeAtual;
            apareceu |= Mostrar(p, opacidadeAtual > 0);
        }
        foreach (Camada c in camadas)
        {
            c.Forca(texturaAtual);
            apareceu |= Mostrar(c, texturaAtual > 0);
        }
        if (apareceu) OrganizarJanelas();
    }

    // Devolve true quando a janela acabou de aparecer.
    static bool Mostrar(Form f, bool mostrar)
    {
        if (mostrar && !f.Visible) { f.Show(); return true; }
        if (!mostrar && f.Visible) f.Hide();
        return false;
    }

    // Película acima de tudo e painel acima da película.
    void OrganizarJanelas()
    {
        bool painelAberto = Visible && WindowState != FormWindowState.Minimized;
        // Não mexe na ordem enquanto a janela de cores está aberta.
        if (painelAberto && !CanFocus) return;
        if (painelAberto)
            Native.SetWindowPos(Handle, Native.TopMost, 0, 0, 0, 0, Native.NoSizeMoveActivate);
        List<Form> todas = new List<Form>();
        foreach (Pelicula p in peliculas) todas.Add(p);
        foreach (Camada c in camadas) todas.Add(c); // a textura entra por último e fica sobre o escurecimento
        foreach (Form p in todas)
            if (p.Visible)
                Native.SetWindowPos(p.Handle, painelAberto ? Handle : Native.TopMost,
                    0, 0, 0, 0, Native.NoSizeMoveActivate);
    }

    // ---------- bandeja e atalhos ----------

    void MontarBandeja()
    {
        ContextMenuStrip menu = new ContextMenuStrip();
        menu.Items.Add("Abrir painel", null, delegate { AbrirPainel(); });
        menu.Items.Add("Ligar ou desligar", null, delegate { ligar.Checked = !ligar.Checked; });
        menu.Items.Add("Voltar ao padrão", null, delegate { VoltarAoPadrao(); });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Sair", null, delegate { Sair(); });
        bandeja.Icon = LerIcone(SystemInformation.SmallIconSize);
        bandeja.Text = "Fumê";
        bandeja.ContextMenuStrip = menu;
        bandeja.DoubleClick += delegate { AbrirPainel(); };
        bandeja.Visible = true;
    }

    void AbrirPainel()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
        OrganizarJanelas();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        const uint CtrlAlt = 0x0002 | 0x0001;
        bool ok = Native.RegisterHotKey(Handle, 1, CtrlAlt, (uint)Keys.F);
        ok &= Native.RegisterHotKey(Handle, 2, CtrlAlt, (uint)Keys.PageUp);
        ok &= Native.RegisterHotKey(Handle, 3, CtrlAlt, (uint)Keys.PageDown);
        if (!ok) atalhos.Text = "Algum atalho (Ctrl+Alt+F, Page Up ou Page Down) já está em uso por outro programa.";
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        for (int i = 1; i <= 3; i++) Native.UnregisterHotKey(Handle, i);
        base.OnHandleDestroyed(e);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == (int)MsgAbrir) { AbrirPainel(); return; }
        if (m.Msg == 0x0312) // WM_HOTKEY
        {
            int id = m.WParam.ToInt32();
            if (id == 1) ligar.Checked = !ligar.Checked;
            else if (id == 2) MudarNivel(nivel + 5);
            else if (id == 3) MudarNivel(nivel - 5);
        }
        base.WndProc(ref m);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        Salvar();
        if (!saindo && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            if (!avisouBandeja)
            {
                avisouBandeja = true;
                bandeja.ShowBalloonTip(4000, "Fumê continua ativo",
                    "Dê dois cliques neste ícone para abrir o painel de novo.", ToolTipIcon.Info);
            }
        }
        base.OnFormClosing(e);
    }

    void Sair()
    {
        saindo = true;
        Salvar();
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= TelaMudou;
        animacao.Stop();
        manterNaFrente.Stop();
        bandeja.Visible = false;
        Application.Exit();
    }

    // ---------- configuração ----------

    void Salvar()
    {
        mudou = false;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Arquivo));
            File.WriteAllLines(Arquivo, new string[] {
                filtro.ToString(), nivel.ToString(),
                corPropria.ToArgb().ToString(), suave.Checked ? "1" : "0",
                textura.ToString(), forca.ToString(), caminhoImagem,
                ligar.Checked ? "1" : "0", comPrevia ? "1" : "0", inicioDecidido ? "1" : "0" });
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    void Carregar()
    {
        try
        {
            if (!File.Exists(Arquivo)) return;
            string[] l = File.ReadAllLines(Arquivo);
            int f, n, c;
            if (l.Length < 4 || !int.TryParse(l[0], out f) || !int.TryParse(l[1], out n)
                || !int.TryParse(l[2], out c)) return;
            filtro = f >= 0 && f < Filtros.Length ? f : 0;
            nivel = Math.Max(0, Math.Min(Maximo, n));
            corPropria = Color.FromArgb(255, Color.FromArgb(c));
            suave.Checked = l[3] == "1";
            int t, q;
            if (l.Length < 7 || !int.TryParse(l[4], out t) || !int.TryParse(l[5], out q)) return;
            textura = t >= 0 && t < Texturas.Nomes.Length ? t : 0;
            forca = Math.Max(0, Math.Min(MaximoTextura, q));
            caminhoImagem = l[6];
            if (l.Length < 10) return;
            ligadoAntes = l[7] == "1";
            comPrevia = l[8] == "1";
            inicioDecidido = l[9] == "1";
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    // O ícone vai embutido no programa, em vários tamanhos.
    static Icon LerIcone(Size tamanho)
    {
        using (Stream f = typeof(Painel).Assembly.GetManifestResourceStream("Fume.ico"))
            return new Icon(f, tamanho);
    }
}

static class Programa
{
    [STAThread]
    static void Main(string[] args)
    {
        bool primeiro;
        using (Mutex m = new Mutex(true, "FumeEscurecedorDeTela", out primeiro))
        {
            if (!primeiro)
            {
                // Já está aberto: pede para a outra cópia mostrar o painel.
                Native.AllowSetForegroundWindow(-1);
                Native.PostMessage(new IntPtr(0xFFFF), Native.RegisterWindowMessage("FumeAbrirPainel"), IntPtr.Zero, IntPtr.Zero);
                return;
            }
            Native.SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new Painel(args.Length > 0 && args[0] == "/inicio"));
        }
    }
}
