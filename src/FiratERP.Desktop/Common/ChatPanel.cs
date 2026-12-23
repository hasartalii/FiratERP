using System.Collections.Generic;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using DevExpress.XtraEditors;
using FiratERP.Core.Logic;
using FiratERP.Core.Models;

namespace FiratERP.Desktop.Common
{
    /// <summary>
    /// Sohbet paneli: hem yolcu tarafındaki "Fırat Asistan" hem de operasyon asistanı bunu kullanır.
    /// Cevaplar <see cref="AssistantEngine"/>'den gelir; kısa bir "yazıyor" animasyonundan sonra eklenir.
    /// </summary>
    public class ChatPanel : Panel
    {
        private readonly AssistantEngine _engine;
        private readonly FlowLayoutPanel _list;
        private readonly TextEdit _input;
        private readonly Timer _typingTimer = new() { Interval = 450 };
        private readonly Timer _dotsTimer = new() { Interval = 300 };
        private TypingBubble? _typing;
        private string? _pending;
        /// <summary>Cevaptaki düğmeye basıldı (ör. "search:VAN", "open:Filo").</summary>
        public event Action<string>? Command;
        /// <summary>Panel başlığındaki kapatma düğmesi; yalnız bağlanırsa görünür.</summary>
        public event Action? CloseRequested { add { _closeRequested += value; _close.Visible = true; } remove => _closeRequested -= value; }
        private Action? _closeRequested; private readonly LabelControl _close = new() { Text = "✕", Cursor = Cursors.Hand, Visible = false, AutoSizeMode = LabelAutoSizeMode.None };

        public ChatPanel(AssistantEngine engine, AppUser? user, string title, string subtitle, bool showFlightCardOnStart)
        {
            _engine = engine;
            BackColor = Theme.Hex("#F6F8FA");
            Dock = DockStyle.Fill;

            var header = new HeaderBar(title, subtitle) { Dock = DockStyle.Top, Height = 72 };
            _close.Appearance.ForeColor = Color.White; _close.Appearance.Font = Theme.F(12f); _close.Appearance.BackColor = Color.Transparent; _close.Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
            _close.Size = new Size(34, 34); header.Controls.Add(_close); header.Resize += (_, __) => _close.Location = new Point(header.Width - 46, 20); _close.Click += (_, __) => _closeRequested?.Invoke();

            _list = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(14, 12, 14, 12), BackColor = BackColor };
            _list.Resize += (_, __) => Relayout();

            var quick = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 88, Padding = new Padding(10, 6, 10, 0), BackColor = BackColor, WrapContents = true, AutoScroll = false };
            quick.Resize += (_, __) => { int x = 0, rows = 1, w = quick.ClientSize.Width - 20; foreach (Control c in quick.Controls) { if (x + c.Width + 6 > w && x > 0) { x = 0; rows++; } x += c.Width + 6; } int h = rows * 40 + 8; if (quick.Height != h) quick.Height = h; };
            foreach (var q in _engine.QuickReplies)
            {
                var b = new SimpleButton { Text = q, Height = 34, Margin = new Padding(3) };
                b.Appearance.Font = Theme.F(8.75f, FontStyle.Bold);
                b.Appearance.ForeColor = Theme.Hex("#0E565C");
                b.Width = TextRenderer.MeasureText(q, b.Appearance.Font).Width + 26;
                b.Click += (_, __) => Ask(q);
                quick.Controls.Add(b);
            }

            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 74, Padding = new Padding(12, 10, 12, 14), BackColor = BackColor };
            _input = new TextEdit { Dock = DockStyle.Fill };
            _input.Properties.NullValuePrompt = "Bir soru sorun…";
            _input.Properties.Appearance.Font = Theme.F(10f);
            _input.Properties.AutoHeight = false;
            _input.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Send(); } };
            var send = new SimpleButton { Text = "Gönder", Dock = DockStyle.Right, Width = 86 };
            send.Appearance.BackColor = Theme.Navy; send.Appearance.ForeColor = Color.White; send.Appearance.Font = Theme.F(9f, FontStyle.Bold);
            send.Click += (_, __) => Send();
            bottom.Controls.Add(_input); bottom.Controls.Add(new Panel { Dock = DockStyle.Right, Width = 8, BackColor = BackColor }); bottom.Controls.Add(send);
            var note = Ui.Label("Yanıtlar uygulamadaki güncel kayıtlardan üretilir", 7.75f, FontStyle.Regular, Theme.Subtle);
            note.Dock = DockStyle.Bottom; note.Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center; note.AutoSizeMode = LabelAutoSizeMode.None; note.Height = 26;

            Controls.Add(_list);
            Controls.Add(quick);
            Controls.Add(bottom);
            Controls.Add(note);
            Controls.Add(header);
            _list.BringToFront();

            _typingTimer.Tick += (_, __) => FinishReply();
            _dotsTimer.Tick += (_, __) => _typing?.Advance();

            Append(_engine.Greeting(user));
        }

        public void Ask(string text)
        {
            if (string.IsNullOrWhiteSpace(text) || _pending != null) return;
            Append(new ChatMessage { Sender = ChatSender.User, Text = text.Trim() });
            _pending = text;
            _typing = new TypingBubble();
            _list.Controls.Add(_typing);
            Relayout();
            _typingTimer.Start(); _dotsTimer.Start();
        }

        public void FocusInput() => _input.Focus();
        private void Send() { var t = _input.Text; _input.Text = ""; Ask(t); }

        private void FinishReply()
        {
            _typingTimer.Stop(); _dotsTimer.Stop();
            if (_typing != null) { _list.Controls.Remove(_typing); _typing.Dispose(); _typing = null; }
            if (_pending == null) return;
            var q = _pending; var m = _engine.Reply(q); _pending = null;
            if (!_engine.Matched && ExternalAssistant.Enabled) { External(q, m); return; }
            Append(m);
        }

        private async void External(string q, ChatMessage fallback)
        {
            _pending = q; _typing = new TypingBubble(); _list.Controls.Add(_typing); Relayout(); _dotsTimer.Start();
            var text = await ExternalAssistant.Ask(q, _engine.Context()); if (IsDisposed) return;
            _dotsTimer.Stop(); if (_typing != null) { _list.Controls.Remove(_typing); _typing.Dispose(); _typing = null; } _pending = null;
            if (string.IsNullOrWhiteSpace(text)) { Append(fallback); return; }
            var m = new ChatMessage { Sender = ChatSender.Assistant, Text = text! }; m.Sources.Add("Yapay zekâ servisi; kayıtlarla doğrulayın"); Append(m);
        }

        /// <summary>Son mesajın düğmeleri (otomatik test için).</summary>
        internal ChatMessage AskNow(string q) { var m = _engine.Reply(q); Append(new ChatMessage { Sender = ChatSender.User, Text = q }); Append(m); return m; }

        private void Append(ChatMessage m)
        {
            var text = m.Text + (m.Sources.Count > 0 ? "\n\nKaynak: " + string.Join(" · ", m.Sources) : "");
            _list.Controls.Add(new Bubble(text, m.Sender == ChatSender.User, m.Attachment));
            if (m.Actions.Count > 0)
            {
                var row = new FlowLayoutPanel { AutoSize = false, WrapContents = true, BackColor = BackColor, Margin = new Padding(0, 0, 0, 10), Padding = new Padding(34, 0, 0, 0), Tag = "actions" };
                foreach (var (label, cmd) in m.Actions)
                {
                    var c = cmd; var b = new SimpleButton { Text = label, Height = 34, Margin = new Padding(4, 0, 4, 6) }; b.Appearance.Font = Theme.F(9.25f, FontStyle.Bold); b.Appearance.ForeColor = Color.White; b.Appearance.BackColor = Theme.Teal; b.Appearance.Options.UseBackColor = b.Appearance.Options.UseForeColor = b.Appearance.Options.UseFont = true;
                    b.Width = TextRenderer.MeasureText(label, b.Appearance.Font).Width + 30; b.Click += (_, __) => Command?.Invoke(c); row.Controls.Add(b);
                }
                _list.Controls.Add(row);
            }
            Relayout();
        }

        private void Relayout()
        {
            int w = _list.ClientSize.Width - _list.Padding.Horizontal - 4;
            foreach (Control c in _list.Controls)
            {
                if (c is Bubble b) b.Fit(w);
                else if (c is FlowLayoutPanel f) { f.Width = w; int x = 38, rows = 1; foreach (Control b2 in f.Controls) { if (x + b2.Width + 8 > w && x > 38) { x = 38; rows++; } x += b2.Width + 8; } f.Height = rows * 40; }
                else c.Width = w;
            }
            if (_list.Controls.Count > 0) _list.ScrollControlIntoView(_list.Controls[_list.Controls.Count - 1]);
        }

        private sealed class HeaderBar : Control
        {
            private readonly string _t, _s;
            public HeaderBar(string t, string s) { _t = t; _s = s; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var bg = new LinearGradientBrush(ClientRectangle, Theme.Navy, Theme.Hex("#1A4E6E"), 0f)) g.FillRectangle(bg, ClientRectangle);
                using (var c = new SolidBrush(Color.FromArgb(36, 255, 255, 255))) g.FillEllipse(c, 16, 15, 42, 42);
                using (var dot = new SolidBrush(Theme.Hex("#3FB950"))) g.FillEllipse(dot, 47, 45, 11, 11);
                using var star = new SolidBrush(Theme.Hex("#8FD6D9"));
                g.FillPolygon(star, new[] { new PointF(37, 25), new PointF(40, 33), new PointF(48, 36), new PointF(40, 39), new PointF(37, 47), new PointF(34, 39), new PointF(26, 36), new PointF(34, 33) });
                using var tf = Theme.F(11f, FontStyle.Bold); using var sf = Theme.F(8.5f);
                TextRenderer.DrawText(g, _t, tf, new Point(68, 16), Color.White);
                TextRenderer.DrawText(g, _s, sf, new Point(69, 40), Color.FromArgb(200, 255, 255, 255));
            }
        }

        private sealed class Bubble : Control
        {
            private readonly bool _mine;
            private Size _textSize; private List<string> _lines = new(); private int _lh;
            /// <summary>Satırları sözcük sınırından böler (GDI, "ğ" ve "₺" yanında sözcüğü ortadan bölebiliyor).</summary>
            private void Split(int max)
            {
                const TextFormatFlags f = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix; int M(string s) => TextRenderer.MeasureText(s, Font, new Size(9999, 99), f).Width; _lines = new();
                foreach (var para in Text.Split('\n')) { var cur = ""; foreach (var w in para.Split(' ')) { var t = cur == "" ? w : cur + " " + w; if (cur != "" && M(t) > max) { _lines.Add(cur); cur = w; } else cur = t; } _lines.Add(cur); }
                _lh = (int)(Font.GetHeight() * 1.18f); _textSize = new Size(_lines.Max(M), _lines.Count * _lh);
            }
            public Bubble(string text, bool mine, string? attachment)
            {
                Text = text; _mine = mine;
                Font = Theme.F(9.75f); Margin = new Padding(0, 0, 0, 10);
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            }
            public void Fit(int width)
            {
                if (width <= 60) return;
                int maxText = (int)(width * 0.78) - 28 - (_mine ? 0 : 38);
                Split(maxText);
                Width = width;
                Height = _textSize.Height + 24;
                Invalidate();
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Parent?.BackColor ?? Color.White);
                int bw = Math.Max(_textSize.Width + 32, 0);
                int x = _mine ? Width - bw : 38;
                if (!_mine)
                {
                    using var av = new LinearGradientBrush(new Rectangle(0, Height - 30, 30, 30), Theme.Teal, Theme.Navy, 45f);
                    g.FillEllipse(av, 0, Height - 30, 30, 30);
                }
                var r = new RectangleF(x, 0, bw, Height - 2);
                using var path = Theme.RoundRect(r, 14);
                using var fill = new SolidBrush(_mine ? Theme.Teal : Color.White);
                g.FillPath(fill, path);
                if (!_mine) using (var pen = new Pen(Theme.Hex("#E6EAEE"))) g.DrawPath(pen, path);
for (int i = 0; i < _lines.Count; i++) TextRenderer.DrawText(g, _lines[i], Font, new Point(x + 15, 12 + i * _lh), _mine ? Color.White : Theme.Text, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }
        }

        private sealed class TypingBubble : Control
        {
            private int _phase;
            public TypingBubble() { Height = 40; Margin = new Padding(0, 0, 0, 10); SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); }
            public void Advance() { _phase = (_phase + 1) % 3; Invalidate(); }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Parent?.BackColor ?? Color.White);
                using var path = Theme.RoundRect(new RectangleF(38, 0, 70, 38), 14);
                using var fill = new SolidBrush(Color.White); g.FillPath(fill, path);
                for (int i = 0; i < 3; i++)
                {
                    using var b = new SolidBrush(Color.FromArgb(i == _phase ? 255 : 80, Theme.Subtle));
                    g.FillEllipse(b, 56 + i * 13, 15, 8, 8);
                }
            }
        }
    }
}
