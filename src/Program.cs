using System.Collections.Concurrent;
using System.Data;
using System.Diagnostics;
using System.Text.RegularExpressions;

ApplicationConfiguration.Initialize();
Application.Run(new MainForm());

sealed class MainForm : Form
{
    private const string DefaultRoot = @"C:\Users\Daniel\Desktop\Projects";
    private const int MaxDepth = 4;
    private const string Detached = "(detached)";
    private static readonly string RootsFile = Path.Combine(AppContext.BaseDirectory, "roots.txt");
    private static readonly string[] SkipDirs = ["node_modules", ".git", "bin", "obj", ".vs", "dist"];

    private static readonly Color Accent = Color.FromArgb(37, 99, 235), Danger = Color.FromArgb(220, 38, 38),
        Muted = Color.FromArgb(107, 114, 128), Line = Color.FromArgb(229, 231, 235), Page = Color.FromArgb(245, 246, 248);

    private readonly TextBox roots = new() { Width = 340, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(4, 5, 4, 0) };
    private readonly TextBox filter = new() { Width = 160, PlaceholderText = "filtrar...", BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(12, 5, 4, 0) };
    private readonly CheckBox delBranch = new() { Text = "apagar branch", AutoSize = true, Margin = new Padding(12, 7, 4, 0) };
    private readonly Button refresh = Btn("Atualizar", Accent, Color.White);
    private readonly Button browse = Btn("+ Pasta", Color.FromArgb(243, 244, 246), Color.FromArgb(55, 65, 81));
    private readonly Button delete = Btn("Eliminar selecionadas", Danger, Color.White);
    private readonly Label status = new() { Dock = DockStyle.Bottom, Height = 28, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(12, 0, 0, 0), ForeColor = Muted, BackColor = Color.White };
    private readonly DataGridView grid = new()
    {
        Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect, RowHeadersVisible = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells, BackgroundColor = Color.White,
        BorderStyle = BorderStyle.None, CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal, GridColor = Line,
        EnableHeadersVisualStyles = false, ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
        ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing, ColumnHeadersHeight = 38,
        RowTemplate = { Height = 34 },
    };

    private static Button Btn(string text, Color back, Color fore)
    {
        var b = new Button
        {
            Text = text, AutoSize = true, MinimumSize = new Size(0, 30), Padding = new Padding(8, 0, 8, 0), Margin = new Padding(4, 0, 4, 0),
            FlatStyle = FlatStyle.Flat, BackColor = back, ForeColor = fore, Cursor = Cursors.Hand, UseVisualStyleBackColor = false,
        };
        b.FlatAppearance.BorderSize = 0;
        return b;
    }
    private readonly DataTable table = new();

    public MainForm()
    {
        Text = "Worktrees";
        Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
        Size = new Size(1200, 650);
        Font = new Font("Segoe UI", 10f);
        BackColor = Page;
        grid.Font = Font; // alternating-row style has no font of its own and would fall back to the 8pt default
        grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Color.FromArgb(249, 250, 251), ForeColor = Color.FromArgb(55, 65, 81), Font = new Font(Font, FontStyle.Bold),
            Padding = new Padding(8, 0, 0, 0), SelectionBackColor = Color.FromArgb(249, 250, 251), SelectionForeColor = Color.FromArgb(55, 65, 81),
        };
        grid.DefaultCellStyle = new DataGridViewCellStyle
        {
            Padding = new Padding(8, 0, 0, 0), SelectionBackColor = Color.FromArgb(219, 234, 254), SelectionForeColor = Color.Black,
        };
        grid.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle(grid.DefaultCellStyle) { BackColor = Color.FromArgb(250, 250, 252) };
        foreach (var (n, t) in new[] { ("Eliminar", typeof(bool)), ("Repo", typeof(string)), ("Branch", typeof(string)),
                     ("Alterações", typeof(int)), ("Último commit", typeof(string)), ("Path", typeof(string)), ("RepoPath", typeof(string)) })
            table.Columns.Add(n, t);
        grid.DataSource = new DataView(table);
        grid.DataBindingComplete += (_, _) => // columns only exist once the grid is bound and shown
        {
            grid.Columns["RepoPath"]!.Visible = false;
            grid.Columns["Path"]!.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            grid.Columns["Eliminar"]!.HeaderText = "";
            foreach (DataGridViewColumn c in grid.Columns) c.ReadOnly = c.Name != "Eliminar";
        };

        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 56, WrapContents = false, Padding = new Padding(12, 12, 12, 0), BackColor = Color.White };
        top.Controls.AddRange([new Label { Text = "Pastas", AutoSize = true, ForeColor = Muted, Margin = new Padding(0, 7, 4, 0) },
            roots, browse, refresh, filter, delBranch, delete]);
        delete.Margin = new Padding(12, 0, 4, 0);
        var sep = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Line };
        Controls.AddRange([grid, status, sep, top]); // grid first so it fills what the docked bars leave
        grid.CellFormatting += (_, e) =>
        {
            if (e.RowIndex < 0 || grid.Columns[e.ColumnIndex].Name != "Alterações" || e.Value is not int n) return;
            e.CellStyle!.ForeColor = n > 0 ? Color.FromArgb(217, 119, 6) : Muted;
            if (n > 0) e.CellStyle.Font = new Font(Font, FontStyle.Bold);
        };

        roots.Text = File.Exists(RootsFile) ? File.ReadAllText(RootsFile).Trim() : DefaultRoot;
        grid.CurrentCellDirtyStateChanged += (_, _) => grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
        grid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0) Process.Start("explorer.exe", (string)((DataRowView)grid.Rows[e.RowIndex].DataBoundItem!)["Path"]);
        };
        filter.TextChanged += (_, _) =>
        {
            var f = Regex.Replace(filter.Text, @"[\[\]%*']", m => m.Value == "'" ? "''" : "[" + m.Value + "]");
            ((DataView)grid.DataSource!).RowFilter = f == "" ? "" : $"Repo LIKE '%{f}%' OR Branch LIKE '%{f}%' OR Path LIKE '%{f}%'";
        };
        browse.Click += (_, _) =>
        {
            using var d = new FolderBrowserDialog();
            if (d.ShowDialog() == DialogResult.OK) roots.Text = roots.Text.Trim().TrimEnd(';') + ";" + d.SelectedPath;
        };
        refresh.Click += async (_, _) => await Reload();
        delete.Click += async (_, _) => await DeleteSelected();
        Shown += async (_, _) => await Reload();
    }

    private async Task Reload()
    {
        File.WriteAllText(RootsFile, roots.Text);
        refresh.Enabled = delete.Enabled = false;
        status.Text = "A procurar...";
        var dirs = roots.Text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var rows = await Task.Run(() => Scan(dirs));
        table.Rows.Clear();
        foreach (var r in rows.OrderBy(r => (string)r[1]).ThenBy(r => (string)r[2])) table.Rows.Add(r);
        status.Text = $"{table.Rows.Count} worktrees (duplo clique abre a pasta)";
        refresh.Enabled = delete.Enabled = true;
    }

    private async Task DeleteSelected()
    {
        grid.EndEdit();
        var sel = table.Rows.Cast<DataRow>().Where(r => (bool)r["Eliminar"]).ToList();
        if (sel.Count == 0) return;
        var dirty = sel.Count(r => (int)r["Alterações"] > 0);
        var msg = $"Eliminar {sel.Count} worktree(s)?" + (dirty > 0 ? $"\n\n{dirty} têm alterações por commitar que se perdem." : "")
                  + (delBranch.Checked ? "\n\nAs branches também são apagadas." : "");
        if (MessageBox.Show(msg, "Confirmar", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;

        var items = sel.Select(r => (Repo: (string)r["RepoPath"], Path: (string)r["Path"], Branch: (string)r["Branch"])).ToList();
        var delB = delBranch.Checked;
        delete.Enabled = false;
        status.Text = "A eliminar...";
        var errors = await Task.Run(() =>
        {
            var errs = new List<string>();
            foreach (var w in items)
            {
                try
                {
                    Git(w.Repo, "worktree", "remove", "--force", w.Path);
                    if (delB && w.Branch != Detached) Git(w.Repo, "branch", "-D", w.Branch);
                }
                catch (Exception e) { errs.Add($"{w.Path}: {e.Message}"); }
            }
            foreach (var r in items.Select(w => w.Repo).Distinct()) try { Git(r, "worktree", "prune"); } catch { }
            return errs;
        });
        if (errors.Count > 0) MessageBox.Show(string.Join("\n\n", errors), "Falhou", MessageBoxButtons.OK, MessageBoxIcon.Error);
        await Reload();
    }

    private static List<object[]> Scan(string[] dirs)
    {
        var found = new ConcurrentBag<object[]>();
        Parallel.ForEach(dirs.SelectMany(d => FindRepos(d, MaxDepth)), repo =>
        {
            try
            {
                string? path = null, branch = Detached;
                var first = true;
                foreach (var l in Git(repo, "worktree", "list", "--porcelain").Split('\n').Select(l => l.TrimEnd('\r')).Append(""))
                {
                    if (l.StartsWith("worktree ")) { path = l[9..].Replace('/', '\\'); branch = Detached; }
                    else if (l.StartsWith("branch ")) branch = l[7..].Replace("refs/heads/", "");
                    else if (l == "" && path != null)
                    {
                        if (!first && Directory.Exists(path))
                        {
                            var changes = Git(path, "status", "--porcelain").Split('\n', StringSplitOptions.RemoveEmptyEntries).Length;
                            found.Add([false, Path.GetFileName(repo), branch, changes, Git(path, "log", "-1", "--format=%cs").Trim(), path, repo]);
                        }
                        first = false; path = null;
                    }
                }
            }
            catch { /* shortcut: repo ilegivel e ignorado em silencio */ }
        });
        return [.. found];
    }

    private static IEnumerable<string> FindRepos(string dir, int depth)
    {
        if (Directory.Exists(Path.Combine(dir, ".git"))) { yield return dir; yield break; }
        if (depth == 0) yield break;
        string[] subs;
        try { subs = Directory.GetDirectories(dir); } catch { yield break; }
        foreach (var s in subs.Where(s => !SkipDirs.Contains(Path.GetFileName(s))))
            foreach (var r in FindRepos(s, depth - 1)) yield return r;
    }

    private static string Git(string dir, params string[] args)
    {
        var psi = new ProcessStartInfo("git") { WorkingDirectory = dir, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
        foreach (var a in args) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi)!;
        var err = p.StandardError.ReadToEndAsync();
        var o = p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        return p.ExitCode == 0 ? o : throw new InvalidOperationException(err.Result.Trim());
    }
}
