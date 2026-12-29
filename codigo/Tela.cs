using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

class Tela : Form
{
    // Cores de todas as janelas. Os textos têm contraste de pelo menos 4,5:1 no Fundo e no branco.
    internal static readonly Color Azul = Color.FromArgb(24, 90, 157), Fundo = Color.FromArgb(245, 247, 250), Verde = Color.FromArgb(22, 120, 60),
        Laranja = Color.FromArgb(166, 82, 0), Vermelho = Color.FromArgb(176, 40, 30), Texto = Color.FromArgb(28, 34, 42), Cinza = Color.FromArgb(88, 96, 106),
        Borda = Color.FromArgb(200, 207, 216), Apagado = Color.FromArgb(226, 230, 235);

    readonly TextBox busca = new TextBox();
    readonly ListView lista = new ListView(), docs = new ListView();
    readonly Label titulo = new Label(), situacao = new Label(), alerta = new Label(), estado = new Label(), dica = new Label();
    readonly CheckBox semAntigos = new CheckBox();
    readonly Button juntar = new Button(), todos = new Button(), abrir = new Button(), pasta = new Button(), pastas = new Button(), conforme = new Button(), mover = new Button(), relista = new Button();
    readonly ProgressBar barra = new ProgressBar();
    readonly TableLayoutPanel aviso = new TableLayoutPanel();
    readonly Label textoAviso = new Label();
    readonly Button novidades = new Button(), atualizar = new Button();
    readonly System.Windows.Forms.Timer olha = new System.Windows.Forms.Timer { Interval = 60 * 60 * 1000 }; // de hora em hora, para quem deixa aberto
    Nova nova;
    readonly LinkLabel ativaMenu = new LinkLabel();
    readonly ComboBox onde = new ComboBox();
    readonly System.Windows.Forms.Timer espera = new System.Windows.Forms.Timer { Interval = 180 };
    const string Todas = "Todas as pastas";

    List<Cliente> clientes = new List<Cliente>();
    readonly HashSet<string> marcados = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, bool> escolha = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase); // documento marcado à mão
    bool enchendo, ocupado, lendo;
    int leitura; DateTime lidoEm; string avisoRede = "";

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, string l);

    [DllImport("user32.dll")] static extern bool ShowScrollBar(IntPtr h, int qual, bool mostra);

    public Tela(string[] soltos, bool atualizado)
    {
        Text = "Dossiê Pronto " + Programa.Versao;
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }
        Font = new Font("Segoe UI", 10f);
        ClientSize = new Size(1180, 700); MinimumSize = new Size(880, 520); ForeColor = Texto;
        StartPosition = FormStartPosition.CenterScreen; BackColor = Fundo; KeyPreview = true; AllowDrop = true;

        var topo = new TableLayoutPanel { Dock = DockStyle.Top, Height = 60, ColumnCount = 4, RowCount = 1, Padding = new Padding(16, 12, 16, 8) };
        topo.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        topo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); topo.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 250)); topo.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); topo.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        // Presos só dos lados, os quatro ficam centrados na mesma linha.
        busca.Font = onde.Font = new Font("Segoe UI", 12f); busca.Anchor = AnchorStyles.Left | AnchorStyles.Right; onde.Anchor = AnchorStyles.Top | busca.Anchor; busca.Margin = new Padding(0, 0, 8, 0);
        Botao(relista, "Atualizar lista", false); Botao(pastas, "Pastas...", false); relista.Anchor = pastas.Anchor = AnchorStyles.None; relista.Margin = new Padding(0, 0, 8, 0); pastas.Margin = new Padding(0);
        topo.Controls.Add(busca, 0, 0); topo.Controls.Add(onde, 1, 0); topo.Controls.Add(relista, 2, 0); topo.Controls.Add(pastas, 3, 0);
        onde.DropDownStyle = ComboBoxStyle.DropDownList; onde.Margin = new Padding(0, 0, 8, 0); onde.Items.Add(Todas); onde.SelectedIndex = 0;

        var meio = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3, Padding = new Padding(16, 0, 16, 0) };
        meio.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56)); meio.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44));
        meio.RowStyles.Add(new RowStyle(SizeType.Absolute, 22)); meio.RowStyles.Add(new RowStyle(SizeType.Absolute, 26)); meio.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        // Em cada lado, o principal na primeira linha e o que pede atenção na segunda. O que não couber termina em "..." e aparece ao parar o mouse.
        foreach (var r in new[] { dica, alerta, titulo, situacao }) { r.Dock = DockStyle.Fill; r.Margin = new Padding(0, 0, 12, 0); r.TextAlign = ContentAlignment.MiddleLeft; r.AutoEllipsis = true; r.UseMnemonic = false; }
        dica.Font = titulo.Font = new Font("Segoe UI", 10f, FontStyle.Bold); alerta.ForeColor = Laranja; estado.UseMnemonic = textoAviso.UseMnemonic = false;
        Lista(lista); lista.CheckBoxes = true; lista.MultiSelect = false;
        lista.Columns.Add("Cliente", 280); lista.Columns.Add("Corretor", 120); lista.Columns.Add("Pasta", 130); lista.Columns.Add("Dossiê", 100);
        Lista(docs); docs.CheckBoxes = true; docs.ShowGroups = true;
        docs.Columns.Add("Documento, na ordem em que entra", 330); docs.Columns.Add("Atenção", 150);
        meio.Controls.Add(dica, 0, 0); meio.Controls.Add(titulo, 1, 0); meio.Controls.Add(alerta, 0, 1); meio.Controls.Add(situacao, 1, 1);
        meio.Controls.Add(Moldura(lista, 12), 0, 2); meio.Controls.Add(Moldura(docs, 0), 1, 2);

        var baixo = new TableLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, RowCount = 3, Padding = new Padding(16, 10, 16, 8) };
        baixo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        semAntigos.Text = "Deixar de fora simulação antiga e documento sem assinatura"; semAntigos.AutoSize = true; semAntigos.Margin = new Padding(0, 0, 24, 4);
        var opcoes = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Margin = new Padding(0) };
        ativaMenu.Text = "Pôr o Comprimir PDF no menu do botão direito"; ativaMenu.AutoSize = true; ativaMenu.Margin = new Padding(0, 1, 0, 4); ativaMenu.LinkColor = Azul;
        ativaMenu.Visible = MenuWindows.PodeAtivar; ativaMenu.LinkClicked += delegate { AtivaMenu(); };
        opcoes.Controls.Add(semAntigos); opcoes.Controls.Add(ativaMenu);
        semAntigos.Checked = Config.SemAntigos;
        // Se a janela estreitar, os botões passam para a linha de baixo.
        var linha = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Margin = new Padding(0) };
        Botao(juntar, "Juntar dossiê", true); Botao(todos, "Juntar todos", false); Botao(abrir, "Abrir dossiê", false); Botao(pasta, "Abrir pasta", false);
        Botao(conforme, "Mandar para conforme", false); conforme.ForeColor = conforme.FlatAppearance.BorderColor = Verde; Botao(mover, "Mover para...", false);
        linha.Controls.AddRange(new Control[] { juntar, todos, abrir, pasta, conforme, mover });
        var fim = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = new Padding(0) };
        fim.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); fim.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 180));
        estado.Dock = DockStyle.Fill; estado.TextAlign = ContentAlignment.MiddleLeft; estado.AutoEllipsis = true;
        barra.Anchor = AnchorStyles.Left | AnchorStyles.Right; barra.Height = 14; barra.Margin = new Padding(0); barra.Visible = false; estado.Margin = new Padding(0, 0, 12, 0);
        fim.Controls.Add(estado, 0, 0); fim.Controls.Add(barra, 1, 0);
        baixo.RowStyles.Add(new RowStyle(SizeType.AutoSize)); baixo.RowStyles.Add(new RowStyle(SizeType.AutoSize)); baixo.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        baixo.Controls.Add(opcoes, 0, 0); baixo.Controls.Add(linha, 0, 1); baixo.Controls.Add(fim, 0, 2);
        Controls.Add(meio); Controls.Add(topo); Controls.Add(baixo);

        aviso.Dock = DockStyle.Top; aviso.Height = 48; aviso.ColumnCount = 3; aviso.Visible = false; aviso.BackColor = Color.FromArgb(255, 243, 205); aviso.Padding = new Padding(16, 4, 8, 4);
        aviso.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); aviso.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); aviso.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        textoAviso.Dock = DockStyle.Fill; textoAviso.TextAlign = ContentAlignment.MiddleLeft; textoAviso.AutoEllipsis = true;
        Botao(novidades, "O que mudou", false); Botao(atualizar, "Atualizar agora", true);
        aviso.Controls.Add(textoAviso, 0, 0); aviso.Controls.Add(novidades, 1, 0); aviso.Controls.Add(atualizar, 2, 0);
        Controls.Add(aviso);
        novidades.Click += delegate { MessageBox.Show(this, nova.Novidades == "" ? "Melhorias e correções." : nova.Novidades, "Versão " + nova.Versao, MessageBoxButtons.OK, MessageBoxIcon.Information); };
        atualizar.Click += delegate { AtualizaAgora(); };
        olha.Tick += delegate { ProcuraVersao(); };
        Shown += delegate { ProcuraVersao(); olha.Start(); if (atualizado) Diz("Programa atualizado para a versão " + Programa.Versao + ".", Verde); };

        busca.HandleCreated += delegate { try { SendMessage(busca.Handle, 0x1501, (IntPtr)1, "Pesquise pelo nome do cliente ou do corretor"); } catch (Exception) { } };
        busca.TextChanged += delegate { Mostra(null); };
        onde.SelectedIndexChanged += delegate { if (!enchendo) Mostra(null); };
        espera.Tick += delegate { espera.Stop(); MostraDocs(); };
        busca.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; JuntaEscolhidos(); }
            else if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; busca.Clear(); }
            else if ((e.KeyCode == Keys.Down || e.KeyCode == Keys.Up) && lista.Items.Count > 0)
            {
                e.SuppressKeyPress = true;
                int i = lista.SelectedIndices.Count > 0 ? lista.SelectedIndices[0] + (e.KeyCode == Keys.Down ? 1 : -1) : 0;
                i = Math.Max(0, Math.Min(lista.Items.Count - 1, i));
                lista.Items[i].Selected = true; lista.EnsureVisible(i);
            }
        };
        KeyDown += (s, e) => { if (e.KeyCode == Keys.F5) AtualizaLista(); };
        relista.Click += delegate { AtualizaLista(); };
        lista.SelectedIndexChanged += delegate { if (!enchendo) { espera.Stop(); espera.Start(); } };
        lista.ItemChecked += (s, e) =>
        {
            if (enchendo) return;
            string p = ((Cliente)e.Item.Tag).Pasta;
            if (e.Item.Checked) marcados.Add(p); else marcados.Remove(p);
            Botoes();
        };
        lista.DoubleClick += delegate { Abre(Atual() == null ? null : Atual().Pasta); };
        docs.ItemCheck += (s, e) => { if (!enchendo && ((Doc)docs.Items[e.Index].Tag).Motivo == "não é PDF nem foto") e.NewValue = CheckState.Unchecked; };
        docs.ItemChecked += (s, e) => { if (!enchendo) { escolha[((Doc)e.Item.Tag).Caminho] = e.Item.Checked; Contagem(); } };
        docs.DoubleClick += delegate { if (docs.SelectedItems.Count > 0) Abre(((Doc)docs.SelectedItems[0].Tag).Caminho); };
        // Botão direito: comprimir o documento, ou o dossiê do cliente.
        var menuDoc = new ContextMenuStrip(); var menuCliente = new ContextMenuStrip();
        var abreDoc = menuDoc.Items.Add("Abrir", null, delegate { if (docs.SelectedItems.Count > 0) Abre(((Doc)docs.SelectedItems[0].Tag).Caminho); });
        var comprimeDoc = menuDoc.Items.Add("Comprimir PDF", null, delegate { ComprimePdfs(DocsEscolhidos()); });
        menuDoc.Opening += (s, e) => { if (docs.SelectedItems.Count == 0) e.Cancel = true; else { abreDoc.Enabled = docs.SelectedItems.Count == 1; var l = DocsEscolhidos(); comprimeDoc.Enabled = !ocupado && l.Count > 0; comprimeDoc.Text = l.Count == 0 || l.All(c => Path.GetExtension(c).Equals(".pdf", StringComparison.OrdinalIgnoreCase)) ? "Comprimir PDF" : "Transformar em PDF comprimido"; } };
        var comprimeDossie = menuCliente.Items.Add("Comprimir dossiê", null, delegate { if (Atual() != null) ComprimePdfs(new List<string> { Atual().Dossie }); });
        menuCliente.Items.Add("Abrir pasta", null, delegate { if (Atual() != null) Abre(Atual().Pasta); });
        menuCliente.Opening += (s, e) => { if (Atual() == null) e.Cancel = true; else { comprimeDossie.Enabled = !ocupado && Atual().Feito != null; comprimeDossie.Text = Atual().Feito != null ? "Comprimir dossiê" : "Comprimir dossiê (ainda não tem)"; } };
        docs.ContextMenuStrip = menuDoc; lista.ContextMenuStrip = menuCliente;
        semAntigos.CheckedChanged += delegate { Config.SemAntigos = semAntigos.Checked; escolha.Clear(); MostraDocs(); };
        juntar.Click += delegate { JuntaEscolhidos(); };
        todos.Click += delegate
        {
            var l = lista.Items.Cast<ListViewItem>().Select(i => (Cliente)i.Tag).ToList();
            if (l.Count > 0 && MessageBox.Show(this, "Juntar o dossiê dos " + l.Count + " clientes da lista?\n\nQuem já tem dossiê ganha um novo no lugar do antigo.", Text,
                MessageBoxButtons.OKCancel, MessageBoxIcon.Question) == DialogResult.OK) Junta(l);
        };
        abrir.Click += delegate { if (Atual() != null) Abre(Atual().Dossie); };
        pasta.Click += delegate { if (Atual() != null) Abre(Atual().Pasta); };
        conforme.Click += delegate { Manda(Escolhidos().Where(c => !EstaEm(c, Motor.Conforme)).ToList(), Motor.Conforme, false); };
        mover.Click += delegate { MenuMover(); };
        pastas.Click += delegate { using (var t = new TelaPastas()) if (t.ShowDialog(this) == DialogResult.OK) Recarrega(); };
        DragEnter += (s, e) => { if (!ocupado && e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
        DragDrop += (s, e) => { var f = (string[])e.Data.GetData(DataFormats.FileDrop); BeginInvoke((Action)(() => Solta(f))); };
        FormClosing += (s, e) => { if (ocupado) { e.Cancel = true; Diz("Espere terminar para fechar.", Laranja); } };
        // A caixa só sabe a própria altura depois de criada; aqui ela é centrada com a busca e os botões.
        Load += delegate { Cabe(this); onde.Margin = new Padding(0, Math.Max(0, (topo.DisplayRectangle.Height - onde.Height) / 2), onde.Margin.Right, 0); };
        lista.Resize += delegate { Colunas(lista); }; docs.Resize += delegate { Colunas(docs); };
        Shown += delegate { Colunas(lista); Colunas(docs); Recarrega(); busca.Focus(); if (soltos.Length > 0) Solta(soltos); };
        Activated += delegate { if (ocupado || lendo || clientes.Count == 0) return; if ((DateTime.Now - lidoEm).TotalSeconds > 60) Recarrega(); else MostraDocs(); };
        // Por último, com tudo já montado: é aqui que os tamanhos crescem com o zoom do Windows.
        AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi;
    }

    // As outras colunas têm a largura do maior texto, até um limite; a primeira ocupa o que sobra, sem rolagem para o lado.
    void Colunas(ListView l)
    {
        int largura = l.ClientSize.Width, resto = largura;
        if (largura < 50) return; // minimizada
        double[] limite = l == lista ? new[] { 0, 0.22, 0.32, 0.22 } : new[] { 0, 0.45 };
        var w = new int[limite.Length];
        for (int i = 1; i < w.Length; i++)
        {
            int k = i;
            int maior = l.Items.Cast<ListViewItem>().Select(x => x.SubItems[k].Text).Concat(new[] { l.Columns[k].Text }).Distinct().Max(t => TextRenderer.MeasureText(t, l.Font).Width);
            w[i] = Math.Min(maior + l.Font.Height / 2, (int)(largura * limite[i])); resto -= w[i];
        }
        w[0] = resto;
        // Primeiro as que diminuem, para a soma nunca passar da largura.
        foreach (int i in Enumerable.Range(0, w.Length).OrderBy(i => w[i] - l.Columns[i].Width)) if (l.Columns[i].Width != w[i]) l.Columns[i].Width = w[i];
        if (l.IsHandleCreated) ShowScrollBar(l.Handle, 0, false); // ao encolher a janela, a barra de baixo ficava sobrando
    }

    /// A janela nunca abre maior que a tela.
    internal static void Cabe(Form f)
    {
        var a = Screen.FromControl(f).WorkingArea;
        if (f.Width <= a.Width && f.Height <= a.Height) return;
        f.MinimumSize = new Size(Math.Min(f.MinimumSize.Width, a.Width), Math.Min(f.MinimumSize.Height, a.Height));
        f.Size = new Size(Math.Min(f.Width, a.Width), Math.Min(f.Height, a.Height));
        f.Location = new Point(a.X + (a.Width - f.Width) / 2, a.Y + (a.Height - f.Height) / 2);
    }

    /// Borda fina e clara em volta de uma lista.
    internal static Panel Moldura(Control c, int direita)
    {
        var p = new Panel { Dock = DockStyle.Fill, BackColor = Borda, Padding = new Padding(1), Margin = new Padding(0, 0, direita, 0) };
        c.Dock = DockStyle.Fill; p.Controls.Add(c); return p;
    }

    static void Lista(ListView l)
    {
        l.View = View.Details; l.FullRowSelect = true; l.HideSelection = false; l.Dock = DockStyle.Fill;
        l.BorderStyle = BorderStyle.None; l.ForeColor = Texto; l.ShowItemToolTips = true; l.HeaderStyle = ColumnHeaderStyle.Nonclickable;
        typeof(Control).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(l, true, null);
    }
    internal static void Botao(Button b, string texto, bool forte)
    {
        b.Text = texto; b.AutoSize = true; b.MinimumSize = new Size(forte ? 170 : 110, 36); b.Margin = new Padding(0, 2, 8, 2);
        b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderColor = Azul; b.BackColor = forte ? Azul : Color.White; b.ForeColor = forte ? Color.White : Azul;
        if (forte)
        {
            b.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            b.EnabledChanged += delegate { b.BackColor = b.Enabled ? Azul : Apagado; b.FlatAppearance.BorderColor = b.Enabled ? Azul : Borda; };
        }
    }

    void Diz(string t, Color c) { estado.Text = t; estado.ForeColor = c; }
    Cliente Atual() { return lista.SelectedItems.Count > 0 ? (Cliente)lista.SelectedItems[0].Tag : null; }

    void Abre(string caminho)
    {
        if (caminho == null) return;
        try { Process.Start(caminho); } catch (Exception e) { Diz("Não consegui abrir: " + e.Message, Laranja); }
    }

    // Lê em segundo plano, pasta por pasta: a rede pode demorar ou estar fora do ar, e a tela não trava.
    void AtualizaLista()
    {
        if (ocupado || lendo) return;
        antes = new HashSet<string>(clientes.Select(c => c.Pasta), StringComparer.OrdinalIgnoreCase);
        Diz("Procurando clientes novos...", Azul); Recarrega();
    }
    HashSet<string> antes; // clientes que já estavam na lista quando a pessoa pediu para atualizar

    void Recarrega()
    {
        int vez = ++leitura; lendo = true; avisoRede = ""; Botoes();
        var raizes = Config.Pastas;
        var t = new Thread(() =>
        {
            var achados = new List<Cliente>(); var fora = new List<string>();
            foreach (string r in raizes)
            {
                Tenta(() => { if (vez == leitura) { dica.Text = "Lendo " + r + "..."; dica.ForeColor = Cinza; } });
                try { if (Directory.Exists(r)) achados.AddRange(Motor.Clientes(new[] { r })); else fora.Add(r); }
                catch (Exception) { fora.Add(r); }
                var ate = achados.GroupBy(c => c.Pasta, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).OrderBy(c => c.Nome, StringComparer.CurrentCultureIgnoreCase).ToList();
                bool ultimo = r == raizes[raizes.Count - 1];
                Tenta(() =>
                {
                    if (vez != leitura || ocupado) return;
                    if (ultimo || ate.Count > clientes.Count) Troca(ate, null);
                });
            }
            Tenta(() =>
            {
                if (vez != leitura) return;
                lendo = false; lidoEm = DateTime.Now; Botoes();
                avisoRede = fora.Count > 0 ? "Sem acesso a " + string.Join(", ", fora) : "";
                if (!ocupado) { if (raizes.Count == 0) Troca(new List<Cliente>(), null); Conta(); }
                if (antes == null || ocupado) { antes = null; return; }
                var novos = clientes.Where(c => !antes.Contains(c.Pasta)).ToList(); antes = null;
                if (fora.Count > 0) Diz("Lista atualizada, mas sem acesso a " + string.Join(", ", fora), Laranja);
                else if (novos.Count == 0) Diz("Lista atualizada. Nenhum cliente novo.", Verde);
                else Diz("Lista atualizada. " + (novos.Count == 1 ? "1 cliente novo: " : novos.Count + " clientes novos: ") + string.Join(", ", novos.Select(c => c.Nome)), Verde);
            });
        });
        t.IsBackground = true; t.Start();
    }
    void Tenta(Action a) { try { BeginInvoke(a); } catch (InvalidOperationException) { } } // janela já fechou

    void Troca(List<Cliente> novos, string selecionar)
    {
        if (selecionar == null && Atual() != null) selecionar = Atual().Pasta;
        clientes = novos;
        marcados.RemoveWhere(m => !clientes.Any(c => c.Pasta.Equals(m, StringComparison.OrdinalIgnoreCase)));
        enchendo = true;
        string era = (string)onde.SelectedItem ?? Todas;
        onde.Items.Clear(); onde.Items.Add(Todas);
        foreach (string p in clientes.Select(c => c.Local).Where(p => p != "").Distinct().OrderBy(p => p, StringComparer.CurrentCultureIgnoreCase)) onde.Items.Add(p);
        onde.SelectedIndex = Math.Max(0, onde.Items.IndexOf(era));
        enchendo = false;
        Mostra(selecionar);
    }

    void Conta()
    {
        int n = lista.Items.Count;
        dica.ForeColor = Texto; alerta.Text = avisoRede;
        dica.Text = (clientes.Count == 0 ? "Nenhum cliente. Clique em Pastas..." : n == 0 ? "Ninguém com esse nome" : n == 1 ? "1 cliente" : n + " clientes");
    }

    void Mostra(string selecionar)
    {
        var termos = Motor.Limpa(busca.Text).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        string so = onde.SelectedIndex > 0 ? (string)onde.SelectedItem : null;
        var acha = clientes.Where(c => { string n = Motor.Limpa(c.Nome + " " + c.Corretor); return (so == null || c.Local == so) && termos.All(t => n.Contains(t)); }).ToList();
        enchendo = true;
        lista.BeginUpdate(); lista.Items.Clear();
        foreach (var c in acha)
        {
            var i = new ListViewItem(new[] { c.Nome, c.Corretor, c.Local, Quando(c.Feito) }) { Tag = c, Checked = marcados.Contains(c.Pasta), UseItemStyleForSubItems = false, ToolTipText = c.Nome + "\n" + c.Corretor + "\n" + c.Local };
            i.SubItems[1].ForeColor = i.SubItems[2].ForeColor = Cinza; i.SubItems[3].ForeColor = c.Feito != null ? Verde : Cinza;
            lista.Items.Add(i);
        }
        int k = Math.Max(0, acha.FindIndex(c => c.Pasta.Equals(selecionar, StringComparison.OrdinalIgnoreCase)));
        if (acha.Count > 0) { lista.Items[k].Selected = true; lista.EnsureVisible(k); }
        lista.EndUpdate(); Colunas(lista);
        enchendo = false;
        Conta();
        Botoes(); espera.Stop(); espera.Start();
    }

    static string Quando(DateTime? f)
    {
        if (f == null) return "não tem";
        var d = f.Value;
        return d.Date == DateTime.Today ? "hoje " + d.ToString("HH:mm") : d.ToString("dd/MM/yy");
    }

    List<Doc> DocsDe(Cliente c) { return DocsDe(c, semAntigos.Checked, escolha); }
    static List<Doc> DocsDe(Cliente c, bool semVelhos, Dictionary<string, bool> mao)
    {
        var l = Motor.Documentos(c.Pasta, semVelhos);
        foreach (var d in l) { bool v; if (mao.TryGetValue(d.Caminho, out v)) d.Entra = v; }
        return l;
    }

    void MostraDocs()
    {
        var c = Atual();
        enchendo = true;
        docs.BeginUpdate(); docs.Items.Clear(); docs.Groups.Clear();
        titulo.Text = c == null ? "" : c.Nome; situacao.Text = "";
        if (c != null)
            try
            {
                var l = DocsDe(c);
                foreach (string p in Motor.Partes)
                {
                    int n = l.Count(d => d.Parte == p);
                    var g = new ListViewGroup(n == 0 ? p + " (vazio)" : p); docs.Groups.Add(g);
                    foreach (var d in l.Where(x => x.Parte == p))
                    {
                        var i = new ListViewItem(new[] { d.Nome, d.Motivo != null ? "fora: " + d.Motivo : d.Aviso ?? "" }, g) { Tag = d, Checked = d.Entra };
                        i.ToolTipText = d.Nome + (i.SubItems[1].Text != "" ? "\n" + i.SubItems[1].Text : "");
                        i.ForeColor = !d.Entra ? Cinza : d.Aviso != null ? Laranja : Texto;
                        docs.Items.Add(i);
                    }
                }
            }
            catch (Exception e) { Diz("Não consegui ler a pasta: " + e.Message, Laranja); }
        docs.EndUpdate(); Colunas(docs);
        enchendo = false;
        Contagem();
    }

    void Contagem()
    {
        var c = Atual();
        if (c != null)
        {
            var l = docs.Items.Cast<ListViewItem>().ToList();
            var falta = Motor.Partes.Where(p => p != Motor.Extratos && !l.Any(i => ((Doc)i.Tag).Parte == p && i.Checked)).ToList();
            int n = l.Count(i => i.Checked);
            situacao.Text = (falta.Count > 0 ? "SEM " + string.Join(", ", falta) + "  |  " : "") + n + (n == 1 ? " documento" : " documentos");
            situacao.ForeColor = falta.Count > 0 ? Laranja : Cinza;
        }
        Botoes();
    }

    void Botoes()
    {
        var c = Atual();
        juntar.Text = marcados.Count > 0 ? "Juntar " + marcados.Count + (marcados.Count == 1 ? " marcado" : " marcados") : "Juntar dossiê";
        juntar.Enabled = !ocupado && (marcados.Count > 0 || c != null);
        todos.Text = "Juntar todos (" + lista.Items.Count + ")";
        todos.Enabled = !ocupado && lista.Items.Count > 0;
        var l = Escolhidos(); string quantos = marcados.Count > 0 ? " (" + marcados.Count + ")" : "";
        conforme.Text = "Mandar para conforme" + quantos; conforme.Enabled = !ocupado && l.Any(x => !EstaEm(x, Motor.Conforme));
        relista.Enabled = !ocupado && !lendo; relista.Text = lendo ? "Atualizando..." : "Atualizar lista";
        mover.Enabled = !ocupado && l.Count > 0;
        atualizar.Enabled = !ocupado; abrir.Enabled = c != null && c.Feito != null; pasta.Enabled = c != null;
        pastas.Enabled = onde.Enabled = busca.Enabled = lista.Enabled = docs.Enabled = semAntigos.Enabled = !ocupado;
    }

    // Os marcados; sem nenhum marcado, o cliente selecionado.
    List<Cliente> Escolhidos()
    {
        var l = clientes.Where(c => marcados.Contains(c.Pasta)).ToList();
        if (l.Count == 0 && Atual() != null) l.Add(Atual());
        return l;
    }
    void JuntaEscolhidos()
    {
        if (ocupado) return;
        var l = Escolhidos();
        if (l.Count > 0) Junta(l);
    }

    List<string> DocsEscolhidos()
    {
        return docs.SelectedItems.Cast<ListViewItem>().Select(i => ((Doc)i.Tag).Caminho).Where(Motor.DaParaComprimir).ToList();
    }

    void ComprimePdfs(List<string> l)
    {
        if (ocupado || l.Count == 0) return;
        ocupado = true; barra.Visible = true; barra.Style = ProgressBarStyle.Marquee; Botoes();
        var t = new Thread(() =>
        {
            var erros = new List<string>(); string ultimo = ""; int bons = 0; var trocas = new Dictionary<string, string>();
            foreach (string p in l)
            {
                string nome = Path.GetFileName(p);
                Na(() => Diz("Comprimindo " + nome + "...", Azul));
                try { var c = Motor.Comprime(p); bons++; ultimo = nome + ": " + c.Texto; if (c.Novo != null) trocas[p] = c.Novo; }
                catch (Exception e) { erros.Add(nome + ": " + (e is Falha ? e.Message : "Erro: " + e.Message)); }
            }
            Na(() =>
            {
                ocupado = false; barra.Style = ProgressBarStyle.Blocks; barra.Visible = false;
                // O que foi marcado ou desmarcado à mão passa para o comprimido.
                foreach (var x in trocas) { bool v; if (escolha.TryGetValue(x.Key, out v)) { escolha.Remove(x.Key); escolha[x.Value] = v; } }
                MostraDocs();
                Diz(l.Count == 1 && bons == 1 ? ultimo + ". O original continua na pasta." : bons + " de " + l.Count + " comprimidos", erros.Count == 0 ? Verde : Laranja);
                if (erros.Count > 0) MessageBox.Show(this, string.Join("\n\n", erros), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            });
        });
        t.IsBackground = true; t.Start();
    }

    static bool EstaEm(Cliente c, string situacao) { return Motor.Situacao(Path.GetDirectoryName(c.Pasta)) == situacao; }

    // Mostra as pastas de situação do mês do cliente e a volta para o mês.
    void MenuMover()
    {
        var l = Escolhidos();
        if (ocupado || l.Count == 0) return;
        ocupado = true; Botoes(); Diz("Vendo as pastas...", Azul);
        var t = new Thread(() =>
        {
            List<string> nomes = null; string erro = null;
            try { nomes = l.GroupBy(c => Motor.Grupo(c), StringComparer.OrdinalIgnoreCase).SelectMany(g => Motor.Situacoes(g.First())).Select(d => Path.GetFileName(d)).ToList(); }
            catch (Exception e) { erro = e.Message; }
            Na(() =>
            {
                ocupado = false; Botoes();
                if (erro != null) { Diz("Não consegui ver as pastas: " + erro, Laranja); return; }
                Diz("", Texto);
                var menu = new ContextMenuStrip { Font = Font };
                foreach (var g in nomes.GroupBy(n => Motor.Situacao(n)))
                {
                    string s = g.Key;
                    if (l.Any(c => !EstaEm(c, s))) menu.Items.Add(g.First(), null, delegate { Manda(l, s, false); });
                }
                if (l.Any(c => !EstaEm(c, null)))
                    menu.Items.Add(l.Count == 1 ? "Voltar para " + Path.GetFileName(Motor.Grupo(l[0])) : "Voltar para a pasta do mês", null, delegate { Manda(l, null, false); });
                if (menu.Items.Count == 0) Diz("Não há outra pasta de situação no mês desse cliente.", Laranja);
                else menu.Show(mover, new Point(0, 0), ToolStripDropDownDirection.AboveRight);
            });
        });
        t.IsBackground = true; t.Start();
    }

    void Manda(List<Cliente> l, string situacao, bool criar)
    {
        if (ocupado || l.Count == 0) return;
        string para = situacao ?? "a pasta do mês";
        if (!criar && l.Count > 1 && MessageBox.Show(this, "Mover " + l.Count + " clientes para " + para + "?", Text, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
        ocupado = true; Botoes(); Diz("Movendo...", Azul);
        var t = new Thread(() =>
        {
            var erros = new List<string>(); var falta = new List<Cliente>(); var foi = new Dictionary<string, string>();
            foreach (var c in l)
            {
                string era = c.Pasta;
                try { if (Motor.Move(c, situacao, criar)) foi[era] = c.Pasta; else falta.Add(c); }
                catch (Exception e) { erros.Add((l.Count > 1 ? c.Nome + "\n" : "") + (e is Falha ? e.Message : "Erro: " + e.Message)); }
            }
            Na(() =>
            {
                ocupado = false; marcados.Clear();
                // O que foi marcado ou desmarcado à mão acompanha a pasta nova.
                foreach (var f in foi)
                    foreach (string k in escolha.Keys.Where(k => k.StartsWith(f.Key + "\\", StringComparison.OrdinalIgnoreCase)).ToList())
                    { bool v = escolha[k]; escolha.Remove(k); escolha[f.Value + k.Substring(f.Key.Length)] = v; }
                Troca(clientes, l[0].Pasta); if (lendo) Recarrega();
                if (foi.Count > 0) Diz(foi.Count == 1 ? l.First(c => foi.ContainsValue(c.Pasta)).Nome + " foi para " + Path.GetFileName(Path.GetDirectoryName(foi.Values.First())) : foi.Count + " clientes movidos", Verde);
                else Diz("Nada foi movido.", Laranja);
                if (erros.Count > 0) MessageBox.Show(this, string.Join("\n\n", erros), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                if (falta.Count > 0 && MessageBox.Show(this, "Não existe a pasta " + para + " em:\n\n" + string.Join("\n", falta.Select(c => Motor.Grupo(c)).Distinct()) + "\n\nCriar \"01- " + situacao + "\" e mover?",
                    Text, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) == DialogResult.OK) Manda(falta, situacao, true);
            });
        });
        t.IsBackground = true; t.Start();
    }

    void Solta(string[] caminhos)
    {
        if (ocupado) return;
        var ps = caminhos.Where(c => Directory.Exists(c) || File.Exists(c)).Select(Motor.PastaDoCliente).Distinct(StringComparer.OrdinalIgnoreCase);
        List<Cliente> l;
        try { l = Motor.Clientes(ps); } catch (Exception e) { Diz("Não consegui abrir o que você soltou: " + e.Message, Laranja); return; }
        if (l.Count == 0) { Diz("Não achei COMPRADOR, FORMULARIOS, IMOVEL ou VENDEDOR no que você soltou.", Laranja); return; }
        Junta(l);
    }

    void Junta(List<Cliente> l)
    {
        bool semVelhos = semAntigos.Checked; var mao = new Dictionary<string, bool>(escolha, StringComparer.OrdinalIgnoreCase);
        ocupado = true; barra.Visible = true; barra.Maximum = l.Count; barra.Value = 0;
        barra.Style = l.Count == 1 ? ProgressBarStyle.Marquee : ProgressBarStyle.Blocks;
        Botoes();
        var erros = new List<string>();
        var t = new Thread(() =>
        {
            for (int i = 0; i < l.Count; i++)
            {
                string frente = l.Count > 1 ? (i + 1) + " de " + l.Count + " - " : "";
                var c = l[i];
                try { Motor.Junta(c, DocsDe(c, semVelhos, mao), m => Na(() => Diz(frente + c.Nome + ": " + m, Azul))); }
                catch (Exception e) { erros.Add((l.Count > 1 ? c.Nome + "\n" : "") + (e is Falha ? e.Message : "Erro: " + e.Message)); }
                try { c.VeDossie(); } catch (Exception) { }
                int feito = i + 1;
                Na(() => barra.Value = feito);
            }
            Na(() =>
            {
                ocupado = false; barra.Style = ProgressBarStyle.Blocks; barra.Visible = false; marcados.Clear();
                string volta = l.Count == 1 ? l[0].Pasta : Atual() == null ? null : Atual().Pasta;
                foreach (var c in l) { int k = clientes.FindIndex(x => x.Pasta.Equals(c.Pasta, StringComparison.OrdinalIgnoreCase)); if (k >= 0) clientes[k].Feito = c.Feito; }
                Mostra(volta); busca.Focus(); if (lendo) Recarrega();
                int bons = l.Count - erros.Count;
                if (l.Count == 1 && bons == 1) Diz("PRONTO: " + Path.GetFileName(l[0].Dossie) + " (" + (new FileInfo(l[0].Dossie).Length / 1048576.0).ToString("0.0") + " MB)", Verde);
                else Diz(bons + " de " + l.Count + " dossiês prontos", erros.Count == 0 ? Verde : Laranja);
                if (erros.Count > 0) MessageBox.Show(this, string.Join("\n\n", erros), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            });
        });
        t.IsBackground = true; t.Start();
    }
    void Na(Action a) { Invoke(a); }

    void ProcuraVersao()
    {
        var t = new Thread(() =>
        {
            Nova n;
            try { n = Atualiza.Procura(); } catch (Exception) { return; } // sem internet: o programa segue normal
            if (n != null) Tenta(() =>
            {
                nova = n;
                textoAviso.Text = "Versão " + n.Versao + " disponível. " + n.Novidades.Split(new[] { '\n' })[0];
                aviso.Visible = true;
            });
        });
        t.IsBackground = true; t.Start();
    }

    // Só no Windows 11, enquanto a opção não está no primeiro menu.
    void AtivaMenu()
    {
        if (ocupado || MessageBox.Show(this, "Mostrar o Comprimir PDF logo no primeiro menu do botão direito, sem precisar de \"Mostrar mais opções\"?\n\nO Windows vai pedir autorização de administrador. É só uma vez neste computador.",
            Text, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
        ocupado = true; Botoes(); ativaMenu.Enabled = false; Diz("Esperando a autorização do Windows...", Azul);
        var t = new Thread(() =>
        {
            bool foi = false; string erro = null;
            try { foi = MenuWindows.Ativa(); } catch (Exception e) { erro = e.Message; }
            Na(() =>
            {
                ocupado = false; Botoes(); ativaMenu.Enabled = true; ativaMenu.Visible = MenuWindows.PodeAtivar;
                if (foi) Diz("Pronto. Clique com o botão direito em um PDF. Se não aparecer, saia do Windows e entre de novo.", Verde);
                else Diz(erro == null ? "Não autorizado. O Comprimir PDF continua em \"Mostrar mais opções\"." : "Não consegui pôr no menu.", Laranja);
                if (erro != null) MessageBox.Show(this, erro, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            });
        });
        t.IsBackground = true; t.Start();
    }

    void AtualizaAgora()
    {
        if (ocupado) return;
        ocupado = true; Botoes(); atualizar.Enabled = false; Diz("Baixando a versão " + nova.Versao + "...", Azul);
        var t = new Thread(() =>
        {
            string exe = null, erro = null;
            try { exe = Atualiza.Baixa(nova); }
            catch (Exception e) { erro = e is Falha ? e.Message : "Veja a internet e tente de novo. (" + e.Message + ")"; }
            Na(() =>
            {
                ocupado = false; Botoes(); atualizar.Enabled = true;
                if (erro != null) { Diz("Não consegui atualizar. " + erro, Laranja); return; }
                try { Process.Start(exe, "--atualizar"); Close(); } catch (Exception e) { Diz("Não consegui abrir o instalador: " + e.Message, Laranja); }
            });
        });
        t.IsBackground = true; t.Start();
    }
}

class TelaPastas : Form
{
    readonly TextBox cola = new TextBox { Anchor = AnchorStyles.Left | AnchorStyles.Right };
    readonly ListBox l = new ListBox { BorderStyle = BorderStyle.None, ForeColor = Tela.Texto, IntegralHeight = false, HorizontalScrollbar = true };
    readonly Label diz = new Label { Dock = DockStyle.Fill, AutoSize = true, Visible = false, UseMnemonic = false, Margin = new Padding(0, 4, 0, 4) };
    readonly Button poe = new Button(), procura = new Button(), tira = new Button(), fecha = new Button();
    bool mudou, vendo;

    public TelaPastas()
    {
        Text = "Pastas dos clientes"; Font = new Font("Segoe UI", 10f);
        ClientSize = new Size(720, 420); MinimumSize = new Size(620, 360); StartPosition = FormStartPosition.CenterParent; MinimizeBox = MaximizeBox = false; ShowInTaskbar = false; AllowDrop = true; BackColor = Tela.Fundo; ForeColor = Tela.Texto;
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }
        Load += delegate { Tela.Cabe(this); };
        l.Items.AddRange(Config.Pastas.ToArray());
        var g = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 5, Padding = new Padding(16, 12, 16, 12) };
        g.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); g.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        // A linha do aviso só ocupa espaço quando há aviso.
        g.RowStyles.Add(new RowStyle(SizeType.Absolute, 26)); g.RowStyles.Add(new RowStyle(SizeType.Absolute, 46)); g.RowStyles.Add(new RowStyle(SizeType.AutoSize)); g.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); g.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var exp = new Label { Dock = DockStyle.Fill, Margin = new Padding(0), TextAlign = ContentAlignment.MiddleLeft, Text = "Cole o caminho da pasta aqui, ou arraste a pasta para esta janela:" };
        cola.Font = new Font("Segoe UI", 12f); cola.Margin = new Padding(0, 0, 8, 0);
        Tela.Botao(poe, "Adicionar", true); poe.MinimumSize = new Size(120, 36); poe.Anchor = AnchorStyles.None; poe.Margin = new Padding(0);
        Tela.Botao(procura, "Procurar...", false); Tela.Botao(tira, "Tirar da lista", false); Tela.Botao(fecha, "Fechar", false);
        var b = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Margin = new Padding(0, 10, 0, 0) };
        b.Controls.AddRange(new Control[] { procura, tira, fecha });
        g.Controls.Add(exp, 0, 0); g.SetColumnSpan(exp, 2);
        g.Controls.Add(cola, 0, 1); g.Controls.Add(poe, 1, 1);
        g.Controls.Add(diz, 0, 2); g.SetColumnSpan(diz, 2);
        var m = Tela.Moldura(l, 0); m.Margin = new Padding(0, 4, 0, 0); g.Controls.Add(m, 0, 3); g.SetColumnSpan(m, 2);
        g.Controls.Add(b, 0, 4); g.SetColumnSpan(b, 2);
        Controls.Add(g);

        Shown += delegate { cola.Focus(); };
        cola.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Adiciona(cola.Text); } };
        poe.Click += delegate { Adiciona(cola.Text); };
        procura.Click += delegate
        {
            using (var f = new FolderBrowserDialog { Description = "Escolha a pasta que guarda os clientes. Para pasta da rede, é mais fácil colar o caminho.", ShowNewFolderButton = false })
                try { if (f.ShowDialog(this) == DialogResult.OK) Adiciona(f.SelectedPath); }
                catch (Exception e) { Diz("Não consegui usar essa pasta. Cole o caminho dela no campo acima.\n" + e.Message, Tela.Vermelho); }
        };
        tira.Click += delegate
        {
            if (l.SelectedIndex < 0) { Diz("Clique primeiro na pasta que quer tirar da lista.", Tela.Laranja); return; }
            l.Items.RemoveAt(l.SelectedIndex); Salva(); Diz("Tirada da lista. A pasta e os arquivos continuam no lugar.", Tela.Texto);
        };
        fecha.Click += delegate { Close(); };
        DragEnter += (s, e) => { if (!vendo && e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
        DragDrop += (s, e) => { string p = ((string[])e.Data.GetData(DataFormats.FileDrop))[0]; BeginInvoke((Action)(() => Adiciona(p))); };
        FormClosing += (s, e) => { if (vendo) e.Cancel = true; else DialogResult = mudou ? DialogResult.OK : DialogResult.Cancel; };
        AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi;
    }

    void Diz(string t, Color c) { diz.Text = t; diz.ForeColor = c; diz.Visible = t != ""; }
    void Salva()
    {
        mudou = true;
        try { Config.Pastas = l.Items.Cast<string>().ToList(); }
        catch (Exception e) { MessageBox.Show(this, "Não consegui salvar a lista de pastas.\n\n" + e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }

    // Confere a pasta em segundo plano (a rede pode demorar) e diz o motivo quando não serve.
    void Adiciona(string texto)
    {
        string p = texto.Trim().Trim(new[] { '"' }).Trim();
        if (p.Length > 3) p = p.TrimEnd(new[] { '\\' }); // "Z:\" precisa da barra
        else if (p.Length == 2 && p[1] == ':') p += "\\";
        Color erro = Tela.Vermelho;
        if (vendo) return;
        if (p == "") { Diz("Cole o caminho da pasta no campo acima.", erro); cola.Focus(); return; }
        if (l.Items.Cast<string>().Any(x => x.Equals(p, StringComparison.OrdinalIgnoreCase))) { Diz("Essa pasta já está na lista.", Tela.Texto); cola.Clear(); return; }
        vendo = true; poe.Enabled = procura.Enabled = tira.Enabled = fecha.Enabled = cola.Enabled = false;
        Diz("Verificando a pasta...", Tela.Texto);
        var t = new Thread(() =>
        {
            string motivo = null; int n = 0;
            try { Directory.GetDirectories(p); n = Motor.Clientes(new[] { p }).Count; }
            catch (UnauthorizedAccessException) { motivo = "Você não tem permissão para abrir essa pasta."; }
            catch (DirectoryNotFoundException) { motivo = "Essa pasta não existe. Confira o caminho."; }
            catch (ArgumentException) { motivo = "Esse caminho não é válido."; }
            catch (NotSupportedException) { motivo = "Esse caminho não é válido."; }
            catch (IOException e) { motivo = "Não consegui abrir: " + e.Message.Trim() + (p.StartsWith("\\\\") ? " Veja se o outro computador está ligado." : ""); }
            catch (Exception e) { motivo = "Não consegui abrir: " + e.Message; }
            BeginInvoke((Action)(() =>
            {
                vendo = false; poe.Enabled = procura.Enabled = tira.Enabled = fecha.Enabled = cola.Enabled = true; cola.Focus();
                if (motivo != null)
                {
                    Diz(motivo + "\n" + p, erro);
                    return;
                }
                l.Items.Add(p); Salva(); cola.Clear();
                if (n == 0) Diz("Adicionada, mas não achei clientes nela. Cada cliente precisa ter as subpastas COMPRADOR, FORMULARIOS, IMOVEL ou VENDEDOR.", Tela.Laranja);
                else Diz("Adicionada: " + n + (n == 1 ? " cliente encontrado." : " clientes encontrados."), Tela.Verde);
            }));
        });
        t.IsBackground = true; t.Start();
    }
}
