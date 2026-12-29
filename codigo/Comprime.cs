// "Comprimir PDF" e "Transformar em PDF comprimido" do botão direito do Windows: janela pequena que comprime os arquivos escolhidos e mostra o resultado.
// O Windows abre um programa por arquivo. Cada um deixa o caminho numa fila, e só o primeiro mostra a janela e faz todos.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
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

    readonly Label diz = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, UseMnemonic = false, Margin = new Padding(0) };
    readonly ProgressBar barra = new ProgressBar { Anchor = AnchorStyles.Left | AnchorStyles.Right, Height = 14, Margin = new Padding(0, 0, 0, 8), Style = ProgressBarStyle.Marquee };
    readonly TextBox feitos = new TextBox { BorderStyle = BorderStyle.None, ForeColor = Tela.Texto, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BackColor = Color.White, TabStop = false };
    readonly Button pasta = new Button(), fecha = new Button();
    bool ocupado = true; string ultimo;

    Comprime()
    {
        Text = "Comprimir PDF - Dossiê Pronto"; Font = new Font("Segoe UI", 10f);
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }
        ClientSize = new Size(620, 280); MinimumSize = new Size(480, 260); StartPosition = FormStartPosition.CenterScreen; BackColor = Tela.Fundo; ForeColor = Tela.Texto;
        Load += delegate { Tela.Cabe(this); };
        var g = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(16, 10, 16, 12) };
        // A linha da barra some quando termina.
        g.RowStyles.Add(new RowStyle(SizeType.Absolute, 32)); g.RowStyles.Add(new RowStyle(SizeType.AutoSize)); g.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); g.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Tela.Botao(pasta, "Abrir pasta", false); Tela.Botao(fecha, "Fechar", false); pasta.Enabled = fecha.Enabled = false;
        var b = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Margin = new Padding(0, 10, 0, 0) };
        b.Controls.AddRange(new Control[] { pasta, fecha });
        g.Controls.Add(diz, 0, 0); g.Controls.Add(barra, 0, 1); var folha = Tela.Moldura(feitos, 0); folha.BackColor = Color.White; folha.Padding = new Padding(8, 6, 0, 6); g.Controls.Add(Tela.Moldura(folha, 0), 0, 2); g.Controls.Add(b, 0, 3);
        Controls.Add(g);
        fecha.Click += delegate { Close(); };
        pasta.Click += delegate { try { Process.Start("explorer.exe", "/select,\"" + ultimo + "\""); } catch (Exception e) { diz.Text = e.Message; } };
        FormClosing += (s, e) => { if (ocupado) { e.Cancel = true; diz.Text = "Espere terminar de comprimir para fechar."; } };
        Shown += delegate { Activate(); var t = new Thread(Trabalha); t.IsBackground = true; t.Start(); };
        AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi;
    }

    void Trabalha()
    {
        int n = 0, bons = 0;
        while (true)
        {
            var l = Pega();
            if (l.Count == 0) { Thread.Sleep(700); l = Pega(); } // os outros arquivos escolhidos podem estar chegando
            if (l.Count == 0) break;
            foreach (string a in l)
            {
                n++;
                Invoke((Action)(() => diz.Text = "Comprimindo " + Path.GetFileName(a) + "..."));
                string r;
                try { var c = Motor.Comprime(a); r = Path.GetFileName(a) + ": " + c.Texto; if (c.Novo != null) { bons++; ultimo = c.Novo; } }
                catch (Exception e) { r = Path.GetFileName(a) + ": " + (e is Falha ? e.Message : "Erro: " + e.Message); }
                Invoke((Action)(() => feitos.AppendText(r + "\r\n")));
            }
        }
        Invoke((Action)(() =>
        {
            ocupado = false; barra.Visible = false; diz.ForeColor = bons == n ? Tela.Verde : Tela.Laranja; fecha.Enabled = true; pasta.Enabled = ultimo != null; fecha.Focus();
            diz.Text = bons == n ? (n == 1 ? "PRONTO. O original continua na pasta." : "PRONTO: " + n + " arquivos. Os originais continuam na pasta.") : bons + " de " + n + " comprimidos";
        }));
    }
}
