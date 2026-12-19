using System.Drawing;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using WindowsPtt.Config;

namespace WindowsPtt.UI;

/// <summary>
/// Edits dictionary corrections as a list: type what Whisper writes and what it should be, then
/// Add. Selecting a rule loads it back into the fields to change it; the × on a row, or Delete,
/// removes it.
/// </summary>
internal sealed class DictionaryEditor : TableLayoutPanel
{
    private const int FieldHeight = 34;
    private const int ArrowWidth = 28;

    private readonly TextBox _heard = new() { AccessibleName = "Heard: the word or phrase Whisper writes", PlaceholderText = "cloud code" };
    private readonly TextBox _replacement = new() { AccessibleName = "Replace with: the text to write instead; leave empty to remove the word", PlaceholderText = "Claude Code" };
    private readonly Button _add;
    private readonly ListBox _rules;
    private readonly Label _empty;
    private readonly Font _heardFont = Theme.Regular(9.5f);
    private readonly Font _replacementFont = Theme.Semibold(9.5f);
    private readonly Font _removedFont = new(Theme.FontFamily, 9.5f, FontStyle.Italic);
    private readonly int _fieldWidth;
    private IButtonControl? _formAcceptButton;

    public DictionaryEditor(IEnumerable<DictionaryEntry> entries, int width, int listHeight)
    {
        ColumnCount = 4;
        RowCount = 3;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Margin = Padding.Empty;
        Padding = Padding.Empty;

        _add = Theme.Button("Add", height: FieldHeight);
        _add.AccessibleName = "Add correction";
        _add.Click += (_, _) => Commit();
        var fieldWidth = _fieldWidth = (width - ArrowWidth - _add.Width - 8) / 2;

        ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, fieldWidth));
        ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, ArrowWidth));
        ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, fieldWidth));
        ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, width - fieldWidth * 2 - ArrowWidth));
        for (var i = 0; i < RowCount; i++) RowStyles.Add(new RowStyle(SizeType.AutoSize));

        Controls.Add(Caption("Whisper writes", fieldWidth), 0, 0);
        Controls.Add(Caption("Replace with", fieldWidth), 2, 0);
        Controls.Add(new InputShell(_heard) { Dock = DockStyle.None, Size = new Size(fieldWidth, FieldHeight) }, 0, 1);
        Controls.Add(new FlushLabel("→", Theme.Regular(11), Theme.Muted)
        {
            Dock = DockStyle.None,
            Size = new Size(ArrowWidth, FieldHeight),
            TextAlign = ContentAlignment.MiddleCenter,
            AccessibleRole = AccessibleRole.None
        }, 1, 1);
        Controls.Add(new InputShell(_replacement) { Dock = DockStyle.None, Size = new Size(fieldWidth, FieldHeight) }, 2, 1);
        _add.Margin = new Padding(8, 0, 0, 0);
        Controls.Add(_add, 3, 1);

        _rules = new ListBox
        {
            Dock = DockStyle.Fill,
            IntegralHeight = false,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Surface,
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = (int)Math.Round(34 * DeviceDpi / 96d),
            AccessibleName = "Dictionary corrections",
            AccessibleDescription = "Select a correction to edit it. Press Delete to remove it."
        };
        _rules.DrawItem += DrawRule;
        _rules.MouseClick += OnRuleClick;
        _rules.SelectedIndexChanged += (_, _) => LoadSelection();
        _rules.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Delete && _rules.SelectedIndex >= 0)
            {
                RemoveAt(_rules.SelectedIndex);
                e.Handled = true;
            }
        };
        _empty = new Label
        {
            Dock = DockStyle.Fill,
            Text = "No corrections yet.\r\nAdd a word Whisper keeps getting wrong.",
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = Theme.Muted,
            BackColor = Theme.Surface,
            Font = Theme.Regular(9.5f),
            UseMnemonic = false
        };
        var list = new BorderPanel { Dock = DockStyle.None, Size = new Size(width, listHeight), Margin = new Padding(0, 12, 0, 0) };
        list.Controls.Add(_rules);
        list.Controls.Add(_empty);
        Controls.Add(list, 0, 2);
        SetColumnSpan(list, 4);

        foreach (var entry in entries.OrderBy(entry => entry.Heard, StringComparer.CurrentCultureIgnoreCase))
        {
            _rules.Items.Add(new DictionaryEntry { Heard = entry.Heard, Replacement = entry.Replacement });
        }

        _heard.TextChanged += (_, _) => UpdateAddButton();
        UpdateAddButton();
        UpdateEmptyState();

        // Enter in the fields adds the rule instead of saving the whole dialog.
        Enter += (_, _) =>
        {
            if (FindForm() is { } form && form.AcceptButton != _add)
            {
                _formAcceptButton = form.AcceptButton;
                form.AcceptButton = _add;
            }
        };
        Leave += (_, _) =>
        {
            if (FindForm() is { } form && form.AcceptButton == _add) form.AcceptButton = _formAcceptButton;
        };
    }

    /// <summary>The rules in the list, plus whatever is typed in the fields and not yet added.</summary>
    public List<DictionaryEntry> GetEntries()
    {
        Commit();
        return _rules.Items.Cast<DictionaryEntry>().Select(entry => new DictionaryEntry { Heard = entry.Heard, Replacement = entry.Replacement }).ToList();
    }

    private static Label Caption(string text, int width) =>
        new WrapLabel(text, Theme.Semibold(9), Theme.Muted, width) { Margin = new Padding(0, 0, 0, 6) };

    private static string Normalize(string value) => Regex.Replace(value, @"\s+", " ").Trim();

    private int IndexOf(string heard)
    {
        for (var i = 0; i < _rules.Items.Count; i++)
        {
            if (string.Equals(((DictionaryEntry)_rules.Items[i]).Heard, heard, StringComparison.CurrentCultureIgnoreCase)) return i;
        }

        return -1;
    }

    private void Commit()
    {
        var heard = Normalize(_heard.Text);
        if (heard.Length == 0)
        {
            return;
        }

        var entry = new DictionaryEntry { Heard = heard, Replacement = Normalize(_replacement.Text) };
        var existing = IndexOf(heard);
        if (existing >= 0) _rules.Items.RemoveAt(existing);
        var insertAt = 0;
        while (insertAt < _rules.Items.Count && string.Compare(((DictionaryEntry)_rules.Items[insertAt]).Heard, heard, StringComparison.CurrentCultureIgnoreCase) < 0)
        {
            insertAt++;
        }

        _rules.Items.Insert(insertAt, entry);
        _rules.ClearSelected();
        _heard.Clear();
        _replacement.Clear();
        UpdateEmptyState();
        if (ContainsFocus) _heard.Focus();
    }

    private void RemoveAt(int index)
    {
        _rules.Items.RemoveAt(index);
        _heard.Clear();
        _replacement.Clear();
        UpdateEmptyState();
    }

    private void LoadSelection()
    {
        if (_rules.SelectedItem is DictionaryEntry entry)
        {
            _heard.Text = entry.Heard;
            _replacement.Text = entry.Replacement;
        }
    }

    private void UpdateAddButton()
    {
        var editing = IndexOf(Normalize(_heard.Text)) >= 0;
        _add.Text = editing ? "Update" : "Add";
        _add.AccessibleName = editing ? "Update correction" : "Add correction";
        _add.Enabled = Normalize(_heard.Text).Length > 0;
        Theme.ApplyButtonColors(_add, primary: false);
    }

    private void UpdateEmptyState()
    {
        _empty.Visible = _rules.Items.Count == 0;
        _rules.Visible = !_empty.Visible;
        UpdateAddButton();
    }

    private Rectangle RemoveBounds(Rectangle row)
    {
        var size = (int)Math.Round(28 * DeviceDpi / 96d);
        return new Rectangle(row.Right - size - 4, row.Top + (row.Height - size) / 2, size, size);
    }

    private void OnRuleClick(object? sender, MouseEventArgs e)
    {
        var index = _rules.IndexFromPoint(e.Location);
        if (index >= 0 && RemoveBounds(_rules.GetItemRectangle(index)).Contains(e.Location))
        {
            RemoveAt(index);
        }
    }

    private void DrawRule(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _rules.Items.Count) return;
        var entry = (DictionaryEntry)_rules.Items[e.Index];
        var selected = (e.State & DrawItemState.Selected) != 0;
        using (var background = new SolidBrush(selected ? Theme.AccentSoft : Theme.Surface))
            e.Graphics.FillRectangle(background, e.Bounds);

        int Scale(int value) => (int)Math.Round(value * DeviceDpi / 96d);
        var remove = RemoveBounds(e.Bounds);
        // Columns match the fields above: the list's 1 px border plus 9 px puts text on the fields' 10 px inset.
        var field = Scale(_fieldWidth);
        const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
        var heardBounds = Rectangle.FromLTRB(e.Bounds.Left + Scale(9), e.Bounds.Top, e.Bounds.Left + field - Scale(9), e.Bounds.Bottom);
        var arrowBounds = new Rectangle(e.Bounds.Left + field - 1, e.Bounds.Top, Scale(ArrowWidth), e.Bounds.Height);
        var replacementBounds = Rectangle.FromLTRB(arrowBounds.Right + Scale(9), e.Bounds.Top, remove.Left - Scale(8), e.Bounds.Bottom);
        TextRenderer.DrawText(e.Graphics, entry.Heard, _heardFont, heardBounds, Theme.Muted, flags);
        TextRenderer.DrawText(e.Graphics, "→", _heardFont, arrowBounds, Theme.Muted, flags | TextFormatFlags.HorizontalCenter);
        if (entry.Replacement.Length == 0)
            TextRenderer.DrawText(e.Graphics, "removed", _removedFont, replacementBounds, Theme.Muted, flags);
        else
            TextRenderer.DrawText(e.Graphics, entry.Replacement, _replacementFont, replacementBounds, Theme.Ink, flags);
        TextRenderer.DrawText(e.Graphics, "✕", _heardFont, remove, Theme.Muted, flags | TextFormatFlags.HorizontalCenter);

        using var line = new Pen(Theme.Border);
        e.Graphics.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _heardFont.Dispose();
            _replacementFont.Dispose();
            _removedFont.Dispose();
        }

        base.Dispose(disposing);
    }
}
