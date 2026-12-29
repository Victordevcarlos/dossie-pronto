// "Comprimir PDF" e "Transformar em PDF comprimido" do botão direito do Windows: janelinha no canto da tela que comprime os arquivos escolhidos e mostra o resultado.
// O Windows abre um programa por arquivo. Cada um deixa o caminho numa fila, e só o primeiro mostra a janela e faz todos.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

class Comprime : Form
{
    static string Fila { get { return Path.Combine(Path.GetTempPath(), "dossie-pronto-comprimir"); } }

    public static void Abre(string[] arquivos)
    {
        Directory.CreateDirectory(Fila);
        var meus = new List<string>();
        foreach (string a in arquivos)
        {
            string nome = Path.Combine(Fila, DateTime.Now.Ticks.ToString("D20") + "-" + Guid.NewGuid().ToString("N"));
            File.WriteAllText(nome + ".tmp", a, Encoding.UTF8); File.Move(nome + ".tmp", nome + ".txt"); // só aparece na fila depois de escrito
            meus.Add(nome + ".txt");
        }
        using (var vez = new Mutex(false, "DossieProntoComprimir"))
        {
            while (true)
            {
                bool minha;
                try { minha = vez.WaitOne(200); } catch (AbandonedMutexException) { minha = true; }
                if (minha) break;
                if (!meus.Any(File.Exists)) return; // a janela aberta já pegou os meus
            }
            try { if (meus.Any(File.Exists)) Application.Run(new Comprime()); }
            finally { vez.ReleaseMutex(); }
        }
    }

    static List<string> Pega()
    {
        var l = new List<string>();
        foreach (string f in Directory.GetFiles(Fila, "*.txt").OrderBy(x => x, StringComparer.Ordinal))
            try { string a = File.ReadAllText(f, Encoding.UTF8); File.Delete(f); if (File.Exists(a)) l.Add(a); }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
        return l;
    }

    static readonly Color Escuro = Color.FromArgb(36, 36, 36), Claro = Color.FromArgb(240, 240, 240), Suave = Color.FromArgb(180, 180, 180);
    readonly Label titulo = new Label { AutoEllipsis = true, UseMnemonic = false, TextAlign = ContentAlignment.MiddleLeft, Bounds = new Rectangle(16, 10, 310, 26) };
    readonly Label diz = new Label { AutoEllipsis = true, UseMnemonic = false, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Suave, Bounds = new Rectangle(16, 66, 236, 36) };
    readonly Barra barra = new Barra { Bounds = new Rectangle(16, 46, 348, 8) };
    readonly Button botao = new Button { Text = "Cancelar", Bounds = new Rectangle(256, 67, 108, 34) }, some = new Button { Text = "\u2715", AccessibleName = "Esconder", Bounds = new Rectangle(336, 8, 32, 30) };
    readonly System.Windows.Forms.Timer relogio = new System.Windows.Forms.Timer { Interval = 40 };
    readonly Motor.Cancela cancela = new Motor.Cancela();
    readonly Stopwatch tempo = Stopwatch.StartNew();
    bool ocupado = true; string ultimo; int prontos, total = 1; DateTime? fechaEm;

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int qual, ref int valor, int tamanho);

    // Aparece por cima, sem tirar o foco do que a pessoa está fazendo e sem botão na barra de tarefas.
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x80 | 0x8; return p; } }
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        try { int redondo = 2; DwmSetWindowAttribute(Handle, 33, ref redondo, 4); } catch (Exception) { } // cantos redondos, só no Windows 11
    }

    Comprime()
    {
        Text = "Comprimir PDF - Dossiê Pronto"; Font = new Font("Segoe UI", 10f); BackColor = Escuro; ForeColor = Claro;
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }
        FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; ClientSize = new Size(380, 114);
        titulo.Font = new Font("Segoe UI", 10f, FontStyle.Bold); titulo.Text = "Comprimir PDF";
        foreach (var b in new[] { botao, some })
        {
            b.FlatStyle = FlatStyle.Flat; b.BackColor = Escuro; b.ForeColor = Claro; b.FlatAppearance.BorderColor = Color.FromArgb(110, 110, 110);
            b.FlatAppearance.MouseOverBackColor = Color.FromArgb(60, 60, 60); b.FlatAppearance.MouseDownBackColor = Color.FromArgb(76, 76, 76);
        }
        some.FlatAppearance.BorderSize = 0;
        Controls.AddRange(new Control[] { titulo, some, barra, diz, botao });
        // O X só esconde: a compressão continua. Se algo der errado, a janelinha volta.
        some.Click += delegate { if (ocupado) Hide(); else Close(); };
        botao.Click += delegate
        {
            if (ocupado) { botao.Enabled = false; diz.Text = "Cancelando..."; cancela.Pede(); return; }
            if (ultimo != null) try { Process.Start("explorer.exe", "/select,\"" + ultimo + "\""); } catch (Exception) { }
            Close();
        };
        relogio.Tick += delegate { Anda(); };
        FormClosing += (s, e) => { if (ocupado) e.Cancel = true; };
        Load += delegate { Canto(Screen.FromPoint(Cursor.Position)); };
        Shown += delegate { relogio.Start(); var t = new Thread(Trabalha); t.IsBackground = true; t.Start(); };
        AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi;
    }

    void Canto(Screen tela)
    {
        var a = tela.WorkingArea; int m = Font.Height * 2 / 3;
        Location = new Point(a.Right - Width - m, a.Bottom - Height - m);
    }

    // O Filee não diz quanto falta de cada arquivo: com um, mostra o tempo; com vários, quantos já ficaram prontos.
    void Anda()
    {
        if (ocupado)
        {
            barra.Feito = (float)prontos / total; barra.Passo++; barra.Invalidate();
            if (!cancela.Pedido) diz.Text = total > 1 ? prontos * 100 / total + "%  |  " + (prontos + 1) + " de " + total : "Comprimindo...  " + (int)tempo.Elapsed.TotalSeconds + " s";
        }
        else if (fechaEm != null)
        {
            if (Bounds.Contains(Cursor.Position)) fechaEm = DateTime.Now.AddSeconds(3); // com o mouse em cima, espera
            else if (DateTime.Now > fechaEm) Close();
        }
    }

    void Trabalha()
    {
        int n = 0, bons = 0; var erros = new List<string>(); string texto = "";
        while (true)
        {
            var l = Pega();
            if (l.Count == 0) { Thread.Sleep(700); l = Pega(); } // os outros arquivos escolhidos podem estar chegando
            if (l.Count == 0) break;
            if (cancela.Pedido) continue; // cancelado: esvazia a fila sem comprimir
            int ate = n + l.Count;
            foreach (string a in l)
            {
                if (cancela.Pedido) break;
                string nome = Path.GetFileName(a);
                Invoke((Action)(() => { total = ate; titulo.Text = nome + " \u2192 " + (nome.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) ? "Comprimir PDF" : "PDF comprimido"); }));
                try { var c = Motor.Comprime(a, cancela); bons++; texto = c.Texto; if (c.Novo != null) ultimo = c.Novo; }
                catch (OperationCanceledException) { break; }
                catch (Exception e) { erros.Add(nome + ": " + (e is Falha ? e.Message : "Erro: " + e.Message)); }
                n++; int feitos = n; Invoke((Action)(() => prontos = feitos));
            }
        }
        Invoke((Action)(() => Termina(n, bons, erros, texto)));
    }

    void Termina(int n, int bons, List<string> erros, string texto)
    {
        ocupado = false;
        if (erros.Count == 0 && (cancela.Pedido || !Visible)) { Close(); return; }
        botao.Enabled = true; botao.Text = ultimo != null ? "Abrir pasta" : "Fechar"; some.AccessibleName = "Fechar";
        if (erros.Count == 0)
        {
            barra.Feito = 1; barra.Pronto = true; barra.Invalidate();
            if (n > 1) titulo.Text = n + " arquivos prontos";
            diz.Text = n > 1 ? "Os originais continuam na pasta." : "Pronto: " + texto; diz.ForeColor = Claro;
            fechaEm = DateTime.Now.AddSeconds(6);
            return;
        }
        var tela = Screen.FromControl(this);
        // Com erro, cresce para caber o motivo e fica aberta até a pessoa fechar.
        titulo.Text = bons == 0 ? "Não consegui comprimir" : bons + " de " + n + " comprimidos";
        barra.Visible = false; diz.AutoEllipsis = true; diz.ForeColor = Color.FromArgb(255, 190, 120); diz.TextAlign = ContentAlignment.TopLeft;
        diz.Text = string.Join("\n\n", erros); diz.Top = barra.Top; diz.Width = barra.Width;
        int alto = TextRenderer.MeasureText(diz.Text, diz.Font, new Size(diz.Width - 4, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 4;
        diz.Height = Math.Min(alto, tela.WorkingArea.Height / 2);
        int vao = Height - botao.Bottom; botao.Top = diz.Bottom + vao; Height = botao.Bottom + vao;
        Canto(tela); Show();
    }

    // Barra fina: o trecho pronto e, enquanto trabalha, um pedaço que corre no que falta.
    class Barra : Control
    {
        public float Feito; public int Passo; public bool Pronto;
        public Barra() { DoubleBuffered = true; TabStop = false; }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var azul = Color.FromArgb(96, 165, 250);
            Risco(e.Graphics, Color.FromArgb(84, 84, 84), 0, Width);
            float x = Width * Feito;
            if (Pronto) { Risco(e.Graphics, Color.FromArgb(74, 190, 120), 0, Width); return; }
            float resto = Width - x, w = Math.Max(Height * 2f, resto * 0.25f), p = x - w + Passo % 50 / 50f * (resto + w);
            float de = Math.Max(x, p), ate = Math.Min(Width, p + w);
            if (ate - de > Height) Risco(e.Graphics, azul, de, ate - de);
            if (x > Height) Risco(e.Graphics, azul, 0, x);
        }
        void Risco(Graphics g, Color c, float x, float w)
        {
            float h = Height - 1;
            using (var f = new System.Drawing.Drawing2D.GraphicsPath()) using (var b = new SolidBrush(c))
            { f.AddArc(x, 0, h, h, 90, 180); f.AddArc(x + w - h - 1, 0, h, h, 270, 180); f.CloseFigure(); g.FillPath(b, f); }
        }
    }
}
