using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace EchecsDames
{
    /// <summary>
    /// Le plateau à l'écran. Il ne connaît que des cases d'affichage (ligne 0 en haut, colonne 0 à gauche) :
    /// la fenêtre lui dit ce qu'il y a dans chaque case et gère le clavier.
    /// Le dessin sert surtout à un voyant qui regarderait la partie.
    /// </summary>
    class Damier : Control
    {
        public int Taille = 8;
        public bool ModeDames;
        public int Ligne, Colonne;
        public Func<int, int, int> Piece = (l, c) => 0;
        public Func<int, int, string> Etiquette;          // petit texte dans la case (numéros des dames)
        public Point? Selection;
        public readonly List<Point> Cibles = new List<Point>();
        public string[] LettresColonnes, ChiffresLignes;

        public Damier()
        {
            SetStyle(ControlStyles.Selectable | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            TabStop = true;
            AccessibleRole = AccessibleRole.Table;
            BackColor = Color.FromArgb(45, 45, 45);
        }

        protected override bool IsInputKey(Keys k)
        {
            if ((k & (Keys.Control | Keys.Alt)) != 0) return false;
            Keys b = k & Keys.KeyCode;
            return b != Keys.Tab;
        }
        protected override bool IsInputChar(char c) { return true; }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
            int marge = 24;
            int cote = Math.Max(8, Math.Min(Width - 2 * marge, Height - 2 * marge) / Taille);
            int x0 = (Width - cote * Taille) / 2, y0 = (Height - cote * Taille) / 2;
            Color clair = ModeDames ? Color.FromArgb(238, 218, 180) : Color.FromArgb(240, 217, 181);
            Color fonce = ModeDames ? Color.FromArgb(120, 78, 45) : Color.FromArgb(181, 136, 99);
            using (var fPetit = new Font("Segoe UI", Math.Max(6, cote / 6f), GraphicsUnit.Pixel))
            using (var fEtiq = new Font("Segoe UI", 12f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var fPiece = new Font("Segoe UI Symbol", cote * 0.72f, GraphicsUnit.Pixel))
            {
                for (int l = 0; l < Taille; l++)
                    for (int c = 0; c < Taille; c++)
                    {
                        var r = new Rectangle(x0 + c * cote, y0 + l * cote, cote, cote);
                        bool sombre = (l + c) % 2 == 1;
                        Color fond = sombre ? fonce : clair;
                        if (Selection.HasValue && Selection.Value.X == c && Selection.Value.Y == l) fond = Color.FromArgb(230, 200, 60);
                        using (var b = new SolidBrush(fond)) g.FillRectangle(b, r);
                        if (Etiquette != null && sombre)
                        {
                            string t = Etiquette(l, c);
                            if (!string.IsNullOrEmpty(t)) g.DrawString(t, fPetit, Brushes.Wheat, r.X + 2, r.Y + 1);
                        }
                        int p = Piece(l, c);
                        if (p != 0) DessinerPiece(g, r, p, fPiece);
                        if (Cibles.Contains(new Point(c, l)))
                        {
                            int d = cote / 4;
                            using (var b = new SolidBrush(Color.FromArgb(160, 40, 160, 60)))
                                g.FillEllipse(b, r.X + (cote - d) / 2, r.Y + (cote - d) / 2, d, d);
                        }
                    }
                // curseur
                var rc = new Rectangle(x0 + Colonne * cote + 2, y0 + Ligne * cote + 2, cote - 4, cote - 4);
                using (var pen = new Pen(Focused ? Color.Red : Color.Gray, 4)) g.DrawRectangle(pen, rc);
                // coordonnées
                if (LettresColonnes != null)
                    for (int c = 0; c < Taille; c++)
                    {
                        var sz = g.MeasureString(LettresColonnes[c], fEtiq);
                        g.DrawString(LettresColonnes[c], fEtiq, Brushes.White, x0 + c * cote + (cote - sz.Width) / 2, y0 + Taille * cote + 4);
                    }
                if (ChiffresLignes != null)
                    for (int l = 0; l < Taille; l++)
                    {
                        var sz = g.MeasureString(ChiffresLignes[l], fEtiq);
                        g.DrawString(ChiffresLignes[l], fEtiq, Brushes.White, x0 - sz.Width - 4, y0 + l * cote + (cote - sz.Height) / 2);
                    }
            }
        }

        void DessinerPiece(Graphics g, Rectangle r, int p, Font f)
        {
            if (ModeDames)
            {
                int m = r.Width / 8;
                var e = new Rectangle(r.X + m, r.Y + m, r.Width - 2 * m, r.Height - 2 * m);
                using (var b = new SolidBrush(p > 0 ? Color.FromArgb(250, 248, 240) : Color.FromArgb(30, 30, 30)))
                    g.FillEllipse(b, e);
                using (var pen = new Pen(p > 0 ? Color.FromArgb(60, 60, 60) : Color.FromArgb(200, 200, 200), 2)) g.DrawEllipse(pen, e);
                if (Math.Abs(p) == 2)
                {
                    var e2 = Rectangle.Inflate(e, -e.Width / 5, -e.Height / 5);
                    using (var pen = new Pen(Color.Goldenrod, Math.Max(2, r.Width / 12))) g.DrawEllipse(pen, e2);
                }
                return;
            }
            const string pleins = " ♟♞♝♜♛♚", vides = " ♙♘♗♖♕♔";
            int t = Math.Abs(p);
            var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            var rf = new RectangleF(r.X, r.Y + r.Height * 0.04f, r.Width, r.Height);
            if (p > 0)
            {
                g.DrawString(pleins[t].ToString(), f, Brushes.White, rf, fmt);
                g.DrawString(vides[t].ToString(), f, Brushes.Black, rf, fmt);
            }
            else g.DrawString(pleins[t].ToString(), f, Brushes.Black, rf, fmt);
        }
    }
}
