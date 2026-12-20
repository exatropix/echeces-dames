using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace EchecsDames
{
    enum TypeJeu { Aucun, Echecs, Dames }

    class Fenetre : Form
    {
        public const string Version = "1.2";
        readonly string dossierDonnees;
        readonly MenuStrip menu = new MenuStrip();
        readonly TextBox page = new TextBox();
        readonly TableLayoutPanel zoneJeu = new TableLayoutPanel();
        readonly Damier damier = new Damier();
        readonly ListBox liste = new ListBox();
        readonly Label etat = new Label { AutoSize = true, Dock = DockStyle.Fill, ForeColor = Color.White };
        readonly Label titreListe = new Label { AutoSize = true, Text = "Coups joués", ForeColor = Color.White };
        ToolStripMenuItem itemBlancs, itemNoirs, itemHasard, itemSons, itemPieceDabord;

        // Partie en cours
        TypeJeu jeu = TypeJeu.Aucun;
        Echecs ech;
        Dames dam;
        bool contreOrdi;
        int niveau = 2;          // 1 débutant, 2 moyen, 3 expert
        int humain = 1;          // couleur du joueur face à l'ordinateur
        bool retourne;
        bool reflechit;
        int generation;          // change à chaque nouvelle partie ou annulation : périme les réflexions en cours
        int selEchecs = -1;      // case sélectionnée aux échecs
        int selDames;            // case sélectionnée aux dames (0 = aucune)
        bool muet;               // pas d'annonce de case pendant la mise en place

        // Options
        int couleurPref;         // 0 blancs, 1 noirs, 2 au hasard
        bool sons = true;
        bool pieceDabord;        // annoncer la pièce avant la case
        readonly Random rnd = new Random();

        // Saisie de coordonnées au clavier
        char colonneAttente;
        string tampon = "";
        DateTime dernierChiffre = DateTime.MinValue;

        public Fenetre()
        {
            dossierDonnees = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EchecsDames");
            LireOptions();

            Text = "Échecs et Dames";
            ClientSize = new Size(940, 680);
            MinimumSize = new Size(640, 480);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 11f);
            BackColor = Color.FromArgb(45, 45, 45);

            ConstruireMenu();
            ConstruirePage();
            ConstruireZoneJeu();
            Controls.Add(zoneJeu);
            Controls.Add(page);
            Controls.Add(menu);
            MainMenuStrip = menu;
            zoneJeu.Visible = false;
            menu.MenuDeactivate += (s, e) => BeginInvoke(new Action(() => { if (ActiveControl == null || !ActiveControl.Visible) FocusPrincipal(); }));
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            page.Focus();
            string test = Environment.GetEnvironmentVariable("ECHECSDAMES_TEST");
            if (test == "echecs") { Nouvelle(TypeJeu.Echecs, true, 2); return; }
            if (test == "dames") { Nouvelle(TypeJeu.Dames, true, 2); return; }
            if (File.Exists(FichierSauvegarde))
            {
                var r = MessageBox.Show(this, "Une partie sauvegardée vous attend. Voulez-vous la reprendre ?", "Échecs et Dames", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (r == DialogResult.Yes) Reprendre(true);
            }
        }

        // ================= Construction =================

        static ToolStripMenuItem Item(string texte, Keys raccourci, Action a)
        {
            var i = new ToolStripMenuItem(texte);
            if (raccourci != Keys.None) i.ShortcutKeys = raccourci;
            i.Click += (s, e) => a();
            return i;
        }

        void ConstruireMenu()
        {
            var fichier = new ToolStripMenuItem("&Fichier");
            var nouvelle = new ToolStripMenuItem("&Nouvelle partie");
            var echecs = new ToolStripMenuItem("&Échecs");
            echecs.DropDownItems.Add(Item("Contre l'ordinateur, niveau &débutant", Keys.None, () => Nouvelle(TypeJeu.Echecs, true, 1)));
            echecs.DropDownItems.Add(Item("Contre l'ordinateur, niveau &moyen", Keys.None, () => Nouvelle(TypeJeu.Echecs, true, 2)));
            echecs.DropDownItems.Add(Item("Contre l'ordinateur, niveau &expert", Keys.None, () => Nouvelle(TypeJeu.Echecs, true, 3)));
            echecs.DropDownItems.Add(Item("Contre l'ordinateur, niveau maî&tre", Keys.None, () => Nouvelle(TypeJeu.Echecs, true, 4)));
            echecs.DropDownItems.Add(Item("À &deux joueurs sur cet ordinateur", Keys.None, () => Nouvelle(TypeJeu.Echecs, false, 2)));
            var dames = new ToolStripMenuItem("&Dames");
            dames.DropDownItems.Add(Item("Contre l'ordinateur, niveau &débutant", Keys.None, () => Nouvelle(TypeJeu.Dames, true, 1)));
            dames.DropDownItems.Add(Item("Contre l'ordinateur, niveau &moyen", Keys.None, () => Nouvelle(TypeJeu.Dames, true, 2)));
            dames.DropDownItems.Add(Item("Contre l'ordinateur, niveau &expert", Keys.None, () => Nouvelle(TypeJeu.Dames, true, 3)));
            dames.DropDownItems.Add(Item("À &deux joueurs sur cet ordinateur", Keys.None, () => Nouvelle(TypeJeu.Dames, false, 2)));
            nouvelle.DropDownItems.Add(echecs);
            nouvelle.DropDownItems.Add(dames);
            fichier.DropDownItems.Add(nouvelle);
            fichier.DropDownItems.Add(Item("&Rejouer au même jeu", Keys.Control | Keys.N, Rejouer));
            fichier.DropDownItems.Add(Item("Sau&vegarder la partie", Keys.Control | Keys.S, () => Sauvegarder(true)));
            fichier.DropDownItems.Add(Item("Re&prendre la partie sauvegardée", Keys.Control | Keys.O, () => Reprendre(true)));
            fichier.DropDownItems.Add(new ToolStripSeparator());
            fichier.DropDownItems.Add(Item("&Quitter", Keys.Control | Keys.Q, Close));

            var partie = new ToolStripMenuItem("&Partie");
            partie.DropDownItems.Add(Item("Où en est la &partie", Keys.F2, () => Parole.Dire(EtatPartie())));
            partie.DropDownItems.Add(Item("Mes &pièces", Keys.F3, () => Parole.Dire(ListerPieces(CouleurJoueur()))));
            partie.DropDownItems.Add(Item("Pièces de l'&adversaire", Keys.Shift | Keys.F3, () => Parole.Dire(ListerPieces(-CouleurJoueur()))));
            partie.DropDownItems.Add(Item("&Coups possibles depuis ou vers cette case", Keys.F4, () => Parole.Dire(CoupsCase())));
            partie.DropDownItems.Add(Item("Lire la &rangée", Keys.F5, () => Parole.Dire(LireRangee())));
            partie.DropDownItems.Add(Item("Lire la co&lonne (échecs) ou les diagonales (dames)", Keys.Shift | Keys.F5, () => Parole.Dire(LireColonne())));
            partie.DropDownItems.Add(Item("&Bilan des pièces", Keys.F6, () => Parole.Dire(Bilan())));
            partie.DropDownItems.Add(Item("&Menaces sur cette case (échecs) ou tous les coups possibles (dames)", Keys.F7, () => Parole.Dire(Menaces())));
            partie.DropDownItems.Add(Item("Conseil de l'&ordinateur", Keys.F8, Conseil));
            partie.DropDownItems.Add(Item("Co&uleur de la case", Keys.F11, () => Parole.Dire(CouleurCase())));
            partie.DropDownItems.Add(Item("Ré&péter la dernière annonce", Keys.F9, () => Parole.Dire(Parole.Derniere ?? "")));
            partie.DropDownItems.Add(new ToolStripSeparator());
            partie.DropDownItems.Add(Item("&Annuler le dernier coup", Keys.Control | Keys.Z, AnnulerCoup));
            partie.DropDownItems.Add(Item("&Retourner le plateau", Keys.Control | Keys.T, Retourner));
            partie.DropDownItems.Add(Item("Aba&ndonner", Keys.Control | Keys.R, Abandonner));

            var options = new ToolStripMenuItem("&Options");
            var couleur = new ToolStripMenuItem("&Votre couleur contre l'ordinateur");
            itemBlancs = Item("&Blancs", Keys.None, () => ChoisirCouleur(0));
            itemNoirs = Item("&Noirs", Keys.None, () => ChoisirCouleur(1));
            itemHasard = Item("Au &hasard", Keys.None, () => ChoisirCouleur(2));
            couleur.DropDownItems.AddRange(new ToolStripItem[] { itemBlancs, itemNoirs, itemHasard });
            options.DropDownItems.Add(couleur);
            itemPieceDabord = Item("Annoncer la &pièce avant la case", Keys.None, () => { pieceDabord = !pieceDabord; itemPieceDabord.Checked = pieceDabord; EcrireOptions(); Parole.Dire(pieceDabord ? "La pièce est annoncée avant la case." : "La case est annoncée avant la pièce."); });
            options.DropDownItems.Add(itemPieceDabord);
            itemSons = Item("&Sons", Keys.None, () => { sons = !sons; itemSons.Checked = sons; EcrireOptions(); Parole.Dire(sons ? "Sons activés." : "Sons désactivés."); });
            options.DropDownItems.Add(itemSons);
            MajCoches();

            var aide = new ToolStripMenuItem("&Aide");
            aide.DropDownItems.Add(Item("&Aide et règles", Keys.F1, () => Aide.Afficher(this)));
            aide.DropDownItems.Add(Item("À &propos", Keys.None, () => MessageBox.Show(this,
                "Échecs et Dames, version " + Version + "\n\nJeux d'échecs et de dames internationales accessibles avec NVDA et JAWS.\nPar Exatropic.\n\nLogiciel libre, sans restriction d'utilisation.",
                "À propos", MessageBoxButtons.OK, MessageBoxIcon.Information)));

            menu.Items.Add(fichier);
            menu.Items.Add(partie);
            menu.Items.Add(options);
            menu.Items.Add(aide);
        }

        void MajCoches()
        {
            itemBlancs.Checked = couleurPref == 0; itemNoirs.Checked = couleurPref == 1; itemHasard.Checked = couleurPref == 2;
            itemSons.Checked = sons; itemPieceDabord.Checked = pieceDabord;
        }

        void ChoisirCouleur(int c)
        {
            couleurPref = c; MajCoches(); EcrireOptions();
            Parole.Dire(c == 0 ? "Vous jouerez les blancs à la prochaine partie." : c == 1 ? "Vous jouerez les noirs à la prochaine partie." : "Votre couleur sera tirée au hasard à la prochaine partie.");
        }

        void ConstruirePage()
        {
            page.Multiline = true;
            page.ReadOnly = true;
            page.Dock = DockStyle.Fill;
            page.BackColor = Color.White;
            page.BorderStyle = BorderStyle.None;
            page.Font = new Font("Segoe UI", 13f);
            page.AccessibleName = "Échecs et Dames";
            page.Text = "Échecs et Dames\r\n\r\nAppuyez sur Alt ou F10 pour ouvrir le menu Fichier, puis choisissez Nouvelle partie.\r\nF1 : aide et règles.";
        }

        void ConstruireZoneJeu()
        {
            var t = zoneJeu;
            t.Dock = DockStyle.Fill; t.ColumnCount = 2; t.RowCount = 3; t.Padding = new Padding(8);
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 68));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            damier.Dock = DockStyle.Fill;
            damier.KeyDown += ToucheDamier;
            damier.KeyPress += CaractereDamier;
            damier.GotFocus += (s, e) => { if (jeu != TypeJeu.Aucun && !muet) Parole.Dire(DecrireCurseur()); };
            damier.MouseDown += CliqueDamier;
            liste.Dock = DockStyle.Fill;
            liste.AccessibleName = "Coups joués";
            liste.Font = new Font("Segoe UI", 11f);
            t.Controls.Add(new Label { AutoSize = true, Text = " ", ForeColor = Color.White }, 0, 0);
            t.Controls.Add(titreListe, 1, 0);
            t.Controls.Add(damier, 0, 1);
            t.Controls.Add(liste, 1, 1);
            t.Controls.Add(etat, 0, 2);
            t.SetColumnSpan(etat, 2);
            damier.TabIndex = 0; liste.TabIndex = 1;
        }

        void FocusPrincipal()
        {
            if (jeu == TypeJeu.Aucun) page.Focus(); else damier.Focus();
        }

        // ================= Nouvelle partie =================

        void Nouvelle(TypeJeu type, bool ordi, int niv)
        {
            generation++;
            reflechit = false;
            jeu = type; contreOrdi = ordi; niveau = niv;
            humain = !ordi ? 1 : couleurPref == 0 ? 1 : couleurPref == 1 ? -1 : (rnd.Next(2) == 0 ? 1 : -1);
            retourne = humain == -1;
            if (type == TypeJeu.Echecs) { ech = new Echecs(); dam = null; } else { dam = new Dames(); ech = null; }
            PreparerAffichage();
            PlacerCurseurDepart();
            if (sons) Bips.Nouveau();
            Parole.Dire(Presentation() + " " + DecrireCurseur());
            Verifier();
        }

        void Rejouer()
        {
            if (jeu == TypeJeu.Aucun) { Parole.Dire("Aucune partie à rejouer. Choisissez Nouvelle partie dans le menu Fichier."); return; }
            Nouvelle(jeu, contreOrdi, niveau);
        }

        string NomNiveau { get { return niveau == 1 ? "débutant" : niveau == 2 ? "moyen" : niveau == 3 ? "expert" : "maître"; } }
        string NomJeu { get { return jeu == TypeJeu.Echecs ? "d'échecs" : "de dames"; } }
        static string NomCouleur(int c) { return c > 0 ? "blancs" : "noirs"; }

        string Presentation()
        {
            string s = "Partie " + NomJeu + (contreOrdi ? " contre l'ordinateur, niveau " + NomNiveau + ". Vous avez les " + NomCouleur(humain) + "." : " à deux joueurs.");
            return s;
        }

        void PreparerAffichage()
        {
            page.Visible = false;
            zoneJeu.Visible = true;
            selEchecs = -1; selDames = 0;
            damier.Selection = null; damier.Cibles.Clear();
            damier.Taille = jeu == TypeJeu.Echecs ? 8 : 10;
            damier.ModeDames = jeu == TypeJeu.Dames;
            damier.AccessibleName = jeu == TypeJeu.Echecs ? "Échiquier" : "Damier";
            damier.Piece = (l, c) => jeu == TypeJeu.Echecs ? ech.P[CaseEchecs(l, c)] : (CaseDames(l, c) == 0 ? 0 : dam.C[CaseDames(l, c)]);
            if (jeu == TypeJeu.Echecs)
            {
                damier.Etiquette = null;
                damier.LettresColonnes = Enumerable.Range(0, 8).Select(c => ((char)('a' + (retourne ? 7 - c : c))).ToString()).ToArray();
                damier.ChiffresLignes = Enumerable.Range(0, 8).Select(l => (retourne ? l + 1 : 8 - l).ToString()).ToArray();
            }
            else
            {
                damier.Etiquette = (l, c) => { int n = CaseDames(l, c); return n == 0 ? null : n.ToString(); };
                damier.LettresColonnes = null; damier.ChiffresLignes = null;
            }
            Text = "Échecs et Dames - " + (jeu == TypeJeu.Echecs ? "Échecs" : "Dames");
            Rafraichir();
            muet = true;
            damier.Focus();
            muet = false;
        }

        void PlacerCurseurDepart()
        {
            if (jeu == TypeJeu.Echecs) PlacerEchecs(humain > 0 ? 12 : 52);       // e2 ou e7
            else PlacerDames(humain > 0 ? 32 : 19);
        }

        // ================= Correspondance cases / affichage =================

        int CaseEchecs(int l, int c) { return retourne ? l * 8 + (7 - c) : (7 - l) * 8 + c; }
        void PlacerEchecs(int s) { damier.Ligne = retourne ? s / 8 : 7 - s / 8; damier.Colonne = retourne ? 7 - s % 8 : s % 8; }
        Point PointEchecs(int s) { return retourne ? new Point(7 - s % 8, s / 8) : new Point(s % 8, 7 - s / 8); }
        int CaseDames(int l, int c) { return retourne ? Dames.Numero(9 - l, 9 - c) : Dames.Numero(l, c); }
        void PlacerDames(int n) { var p = PointDames(n); damier.Ligne = p.Y; damier.Colonne = p.X; }
        Point PointDames(int n) { int l, c; Dames.Coord(n, out l, out c); return retourne ? new Point(9 - c, 9 - l) : new Point(c, l); }
        int CaseCurseurEchecs { get { return CaseEchecs(damier.Ligne, damier.Colonne); } }
        int CaseCurseurDames { get { return CaseDames(damier.Ligne, damier.Colonne); } }

        int Trait { get { return jeu == TypeJeu.Echecs ? ech.Trait : jeu == TypeJeu.Dames ? dam.Trait : 1; } }
        FinPartie Fin { get { return jeu == TypeJeu.Echecs ? ech.Fin : jeu == TypeJeu.Dames ? dam.Fin : FinPartie.EnCours; } }
        int CouleurJoueur() { return contreOrdi ? humain : Trait; }

        // ================= Annonces des cases =================

        string DecrireCurseur()
        {
            if (jeu == TypeJeu.Echecs)
            {
                int s = CaseCurseurEchecs;
                string piece = Echecs.NomPieceComplet(ech.P[s]);
                string txt = pieceDabord && ech.P[s] != 0 ? piece + ", " + Echecs.NomCase(s) : Echecs.NomCase(s) + ", " + piece;
                if (selEchecs >= 0 && selEchecs != s && ech.Legaux().Any(c => c.De == selEchecs && c.A == s))
                    txt += ech.P[s] != 0 ? ", prise possible" : ", possible";
                if (selEchecs == s) txt += ", sélectionné";
                return txt;
            }
            if (jeu == TypeJeu.Dames)
            {
                int n = CaseCurseurDames;
                if (n == 0) return "case claire";
                string piece = Dames.NomPiece(dam.C[n]);
                string txt = pieceDabord && dam.C[n] != 0 ? piece + ", " + n : n + ", " + piece;
                if (selDames != 0 && selDames != n && dam.Legaux().Any(c => c.De == selDames && c.A == n)) txt += ", possible";
                if (selDames == n) txt += ", sélectionné";
                return txt;
            }
            return "";
        }

        // ================= Clavier =================

        void ToucheDamier(object sender, KeyEventArgs e)
        {
            if (jeu == TypeJeu.Aucun || e.Control || e.Alt) return;
            int dl = 0, dc = 0;
            switch (e.KeyCode)
            {
                case Keys.Up: dl = -1; break;
                case Keys.Down: dl = 1; break;
                case Keys.Left: dc = -1; break;
                case Keys.Right: dc = 1; break;
                case Keys.Home: dl = -1; dc = -1; break;       // diagonales, comme le pavé numérique : 7 9 1 3
                case Keys.PageUp: dl = -1; dc = 1; break;
                case Keys.End: dl = 1; dc = -1; break;
                case Keys.PageDown: dl = 1; dc = 1; break;
                case Keys.Enter:
                case Keys.Space:
                    e.Handled = true; e.SuppressKeyPress = true; Activer(); return;
                case Keys.Escape:
                    e.Handled = true; e.SuppressKeyPress = true;
                    if (selEchecs >= 0 || selDames != 0) { Deselectionner(); Parole.Dire("Sélection annulée."); }
                    return;
                default: return;
            }
            e.Handled = true; e.SuppressKeyPress = true;
            Deplacer(dl, dc);
        }

        void Deplacer(int dl, int dc)
        {
            int n = damier.Taille;
            int l = damier.Ligne, c = damier.Colonne;
            if (jeu == TypeJeu.Dames && dl == 0) dc *= 2;                  // gauche, droite : case foncée suivante de la rangée
            int nl = l + dl, nc = c + dc;
            if (jeu == TypeJeu.Dames && dc == 0 && dl != 0)                 // haut, bas : case foncée la plus proche, à gauche d'abord
            {
                nc = c - 1;
                if (nc < 0 || (nl + nc) % 2 == 0) nc = c + 1;
            }
            if (nl < 0 || nl >= n || nc < 0 || nc >= n) { if (sons) Bips.Bord(); else System.Media.SystemSounds.Beep.Play(); return; }
            damier.Ligne = nl; damier.Colonne = nc;
            damier.Invalidate();
            Parole.Dire(DecrireCurseur());
        }

        void CaractereDamier(object sender, KeyPressEventArgs e)
        {
            if (jeu == TypeJeu.Aucun) return;
            char ch = char.ToLower(e.KeyChar);
            if (jeu == TypeJeu.Echecs)
            {
                if (ch >= 'a' && ch <= 'h') { colonneAttente = ch; e.Handled = true; return; }
                if (ch >= '1' && ch <= '8')
                {
                    e.Handled = true;
                    int col = colonneAttente != 0 ? colonneAttente - 'a' : CaseCurseurEchecs % 8;
                    colonneAttente = (char)0;
                    PlacerEchecs((ch - '1') * 8 + col);
                    damier.Invalidate();
                    Parole.Dire(DecrireCurseur());
                }
                return;
            }
            if (char.IsDigit(ch))
            {
                e.Handled = true;
                if ((DateTime.Now - dernierChiffre).TotalMilliseconds > 1500) tampon = "";
                dernierChiffre = DateTime.Now;
                tampon += ch;
                int v;
                if (!int.TryParse(tampon, out v) || v > 50) { tampon = ch.ToString(); int.TryParse(tampon, out v); }
                if (v >= 1 && v <= 50)
                {
                    PlacerDames(v);
                    damier.Invalidate();
                    Parole.Dire(DecrireCurseur());
                }
            }
        }

        void CliqueDamier(object sender, MouseEventArgs e)
        {
            if (jeu == TypeJeu.Aucun) return;
            int marge = 24, t = damier.Taille;
            int cote = Math.Max(8, Math.Min(damier.Width - 2 * marge, damier.Height - 2 * marge) / t);
            int x0 = (damier.Width - cote * t) / 2, y0 = (damier.Height - cote * t) / 2;
            int c = (e.X - x0) / cote, l = (e.Y - y0) / cote;
            if (e.X < x0 || e.Y < y0 || c >= t || l >= t) return;
            if (jeu == TypeJeu.Dames && CaseDames(l, c) == 0) return;
            damier.Ligne = l; damier.Colonne = c;
            damier.Invalidate();
            Activer();
        }

        // ================= Jouer =================

        bool HumainPeutJouer(bool annoncer)
        {
            if (jeu == TypeJeu.Aucun) return false;
            if (Fin != FinPartie.EnCours) { if (annoncer) Parole.Dire("La partie est terminée. Ctrl+N pour rejouer."); return false; }
            if (reflechit) { if (annoncer) Parole.Dire("L'ordinateur réfléchit, patientez un instant."); return false; }
            if (contreOrdi && Trait != humain) return false;
            return true;
        }

        void Deselectionner()
        {
            selEchecs = -1; selDames = 0;
            damier.Selection = null; damier.Cibles.Clear();
            damier.Invalidate();
        }

        void Activer()
        {
            if (!HumainPeutJouer(true)) return;
            if (jeu == TypeJeu.Echecs) ActiverEchecs(); else ActiverDames();
        }

        void Erreur(string texte)
        {
            if (sons) Bips.Erreur();
            Parole.Dire(texte);
        }

        void ActiverEchecs()
        {
            int s = CaseCurseurEchecs;
            int p = ech.P[s];
            var legaux = ech.Legaux();
            if (selEchecs < 0 || (p * ech.Trait > 0 && s != selEchecs))
            {
                if (p * ech.Trait <= 0)
                {
                    Erreur(selEchecs < 0 ? (p == 0 ? "Case vide. Choisissez d'abord une de vos pièces." : "Ce n'est pas votre pièce.") : "Coup impossible.");
                    return;
                }
                var depuis = legaux.Where(c => c.De == s).ToList();
                string nom = Echecs.Majuscule(Echecs.NomPiece(p)) + " " + Echecs.NomCase(s);
                if (depuis.Count == 0)
                {
                    Erreur(nom + " ne peut pas bouger." + (ech.EnEchec(ech.Trait) ? " Vous êtes en échec." : ""));
                    return;
                }
                selEchecs = s;
                damier.Selection = PointEchecs(s);
                damier.Cibles.Clear();
                var cibles = depuis.Select(c => c.A).Distinct().ToList();
                foreach (var a in cibles) damier.Cibles.Add(PointEchecs(a));
                damier.Invalidate();
                if (sons) Bips.Selection();
                Parole.Dire(nom + " sélectionné. " + (cibles.Count == 1 ? "Une destination : " : cibles.Count + " destinations : ") + string.Join(", ", cibles.Select(Echecs.NomCase)) + ".");
                return;
            }
            if (s == selEchecs) { Deselectionner(); Parole.Dire("Sélection annulée."); return; }
            var coups = legaux.Where(c => c.De == selEchecs && c.A == s).ToList();
            if (coups.Count == 0)
            {
                Erreur(Echecs.Majuscule(Echecs.NomPiece(ech.P[selEchecs])) + " " + Echecs.NomCase(selEchecs) + " ne peut pas aller en " + Echecs.NomCase(s) + ".");
                return;
            }
            if (coups.Count > 1) { ChoisirPromotion(coups); return; }
            JouerHumainEchecs(coups[0]);
        }

        void ChoisirPromotion(List<CoupEchecs> coups)
        {
            var m = new ContextMenuStrip();
            m.AccessibleName = "Promotion du pion";
            foreach (int t in new[] { Echecs.Dame, Echecs.Cavalier, Echecs.Tour, Echecs.Fou })
            {
                var c = coups.First(x => x.Promo == t);
                var it = new ToolStripMenuItem("&" + Echecs.Majuscule(Echecs.NomPiece(t)));
                it.Click += (s, e) => BeginInvoke(new Action(() => JouerHumainEchecs(c)));
                m.Items.Add(it);
            }
            Parole.Dire("Promotion : choisissez la pièce.");
            var r = damier.ClientRectangle;
            m.Show(damier, new Point(r.Width / 3, r.Height / 3));
            m.Items[0].Select();
        }

        void JouerHumainEchecs(CoupEchecs c)
        {
            if (!HumainPeutJouer(true)) return;
            bool prise = ech.P[c.A] != 0 || c.Drapeau == 1;
            string desc = ech.Jouer(c);
            Deselectionner();
            Rafraichir();
            SonCoup(prise, c.Promo != 0, ech.Fin == FinPartie.EnCours && ech.EnEchec(ech.Trait));
            Parole.Dire((contreOrdi ? "" : (ech.Trait > 0 ? "Noirs : " : "Blancs : ")) + desc + ".");
            ApresCoup();
        }

        void ActiverDames()
        {
            int n = CaseCurseurDames;
            if (n == 0) return;
            int p = dam.C[n];
            var legaux = dam.Legaux();
            bool prisesObligatoires = legaux.Count > 0 && legaux[0].Prises.Count > 0;
            if (selDames == 0 || (p * dam.Trait > 0 && n != selDames))
            {
                if (p * dam.Trait <= 0)
                {
                    Erreur(selDames == 0 ? (p == 0 ? "Case vide. Choisissez d'abord une de vos pièces." : "Ce n'est pas votre pièce.") : "Coup impossible.");
                    return;
                }
                var depuis = legaux.Where(c => c.De == n).ToList();
                string nom = (Math.Abs(p) == 1 ? "Pion " : "Dame ") + n;
                if (depuis.Count == 0)
                {
                    if (prisesObligatoires)
                    {
                        var qui = legaux.Select(c => c.De).Distinct().ToList();
                        int nb = legaux[0].Prises.Count;
                        Erreur("Prise obligatoire" + (nb > 1 ? " de " + nb + " pièces" : "") + ". " + (qui.Count == 1 ? "Seule la pièce en " + qui[0] + " peut prendre." : "Les pièces qui peuvent prendre sont en " + Dames.Liste(qui) + "."));
                    }
                    else Erreur(nom + " ne peut pas bouger.");
                    return;
                }
                selDames = n;
                damier.Selection = PointDames(n);
                damier.Cibles.Clear();
                var cibles = depuis.Select(c => c.A).Distinct().ToList();
                foreach (var a in cibles) damier.Cibles.Add(PointDames(a));
                damier.Invalidate();
                if (sons) Bips.Selection();
                string txt = nom + " sélectionné. ";
                if (prisesObligatoires) txt += "Prise de " + depuis[0].Prises.Count + (depuis[0].Prises.Count > 1 ? " pièces. " : " pièce. ");
                txt += (cibles.Count == 1 ? "Une destination : " : cibles.Count + " destinations : ") + Dames.Liste(cibles) + ".";
                Parole.Dire(txt);
                return;
            }
            if (n == selDames) { Deselectionner(); Parole.Dire("Sélection annulée."); return; }
            var coups = legaux.Where(c => c.De == selDames && c.A == n).ToList();
            if (coups.Count == 0)
            {
                Erreur("Impossible d'aller de " + selDames + " en " + n + ".");
                return;
            }
            if (coups.Count > 1) { ChoisirRafle(coups); return; }
            JouerHumainDames(coups[0]);
        }

        void ChoisirRafle(List<CoupDames> coups)
        {
            var m = new ContextMenuStrip();
            m.AccessibleName = "Choix de la rafle";
            foreach (var c in coups)
            {
                var cc = c;
                var it = new ToolStripMenuItem(dam.Decrire(c));
                it.Click += (s, e) => BeginInvoke(new Action(() => JouerHumainDames(cc)));
                m.Items.Add(it);
            }
            Parole.Dire("Plusieurs chemins mènent à cette case : choisissez les pièces à prendre.");
            var r = damier.ClientRectangle;
            m.Show(damier, new Point(r.Width / 4, r.Height / 3));
            m.Items[0].Select();
        }

        void JouerHumainDames(CoupDames c)
        {
            if (!HumainPeutJouer(true)) return;
            bool promo = Math.Abs(dam.C[c.De]) == 1 && Dames.Ligne(c.A) == (dam.C[c.De] > 0 ? 0 : 9);
            string desc = dam.Jouer(c);
            Deselectionner();
            Rafraichir();
            SonCoup(c.Prises.Count > 0, promo, false);
            Parole.Dire((contreOrdi ? "" : (dam.Trait > 0 ? "Noirs : " : "Blancs : ")) + desc + ".");
            ApresCoup();
        }

        void SonCoup(bool prise, bool promo, bool echec)
        {
            if (!sons) return;
            if (echec) Bips.Echec();
            else if (promo) Bips.Promotion();
            else if (prise) Bips.Prise();
            else Bips.Pose();
        }

        void ApresCoup()
        {
            if (Fin != FinPartie.EnCours) { AnnoncerFin(); return; }
            if (!contreOrdi)
            {
                Parole.Dire("Aux " + NomCouleur(Trait) + " de jouer." + (jeu == TypeJeu.Echecs && ech.EnEchec(ech.Trait) ? " Vous êtes en échec." : ""), false);
                return;
            }
            if (Trait != humain) LancerOrdi();
        }

        void Verifier()
        {
            if (contreOrdi && Fin == FinPartie.EnCours && Trait != humain && !reflechit) LancerOrdi();
        }

        void LancerOrdi()
        {
            reflechit = true;
            int gen = generation;
            int niv = niveau;
            var t = jeu;
            Echecs copieE = t == TypeJeu.Echecs ? ech.CopiePosition() : null;
            Dames copieD = t == TypeJeu.Dames ? dam.CopiePosition() : null;
            var th = new Thread(() =>
            {
                var debut = DateTime.Now;
                CoupEchecs ce = default(CoupEchecs); CoupDames cd = null;
                try
                {
                    if (t == TypeJeu.Echecs) ce = new IAEchecs().Choisir(copieE, niv);
                    else cd = new IADames().Choisir(copieD, niv);
                }
                catch { }
                // laisser le temps d'entendre son propre coup
                int attente = 700 - (int)(DateTime.Now - debut).TotalMilliseconds;
                if (attente > 0) Thread.Sleep(attente);
                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        if (gen != generation) return;
                        reflechit = false;
                        if (t == TypeJeu.Echecs) JouerOrdiEchecs(ce); else if (cd != null) JouerOrdiDames(cd);
                    }));
                }
                catch { }
            }) { IsBackground = true };
            th.Start();
        }

        void JouerOrdiEchecs(CoupEchecs c)
        {
            var legal = ech.Legaux().Where(x => x.Egal(c)).ToList();
            if (legal.Count == 0) return;
            c = legal[0];
            bool prise = ech.P[c.A] != 0 || c.Drapeau == 1;
            string desc = ech.Jouer(c);
            Deselectionner();
            Rafraichir();
            bool echec = ech.Fin == FinPartie.EnCours && ech.EnEchec(ech.Trait);
            SonCoup(prise, c.Promo != 0, echec);
            Parole.Dire("L'ordinateur joue : " + desc + ".", false);
            if (ech.Fin != FinPartie.EnCours) AnnoncerFin();
        }

        void JouerOrdiDames(CoupDames c)
        {
            var legal = dam.Legaux().FirstOrDefault(x => x.Egal(c));
            if (legal == null) return;
            bool promo = Math.Abs(dam.C[legal.De]) == 1 && Dames.Ligne(legal.A) == (dam.C[legal.De] > 0 ? 0 : 9);
            string desc = dam.Jouer(legal);
            Deselectionner();
            Rafraichir();
            SonCoup(legal.Prises.Count > 0, promo, false);
            string txt = "L'ordinateur joue : " + desc + ".";
            if (dam.Fin == FinPartie.EnCours)
            {
                var l = dam.Legaux();
                if (l.Count > 0 && l[0].Prises.Count > 0) txt += " À vous : prise obligatoire.";
            }
            Parole.Dire(txt, false);
            if (dam.Fin != FinPartie.EnCours) AnnoncerFin();
        }

        void AnnoncerFin()
        {
            var f = Fin;
            int g = jeu == TypeJeu.Echecs ? ech.Gagnant : dam.Gagnant;
            string txt;
            switch (f)
            {
                case FinPartie.Mat:
                    txt = jeu == TypeJeu.Echecs ? "Échec et mat ! " : "Les " + NomCouleur(-g) + " ne peuvent plus jouer. ";
                    break;
                case FinPartie.Pat: txt = "Pat : le roi n'est pas en échec mais aucun coup n'est possible. Partie nulle."; break;
                case FinPartie.CinquanteCoups: txt = jeu == TypeJeu.Echecs ? "Cinquante coups sans prise ni coup de pion : partie nulle." : "Vingt-cinq coups de dames sans prise : partie nulle."; break;
                case FinPartie.Repetition: txt = "La même position est revenue trois fois : partie nulle."; break;
                case FinPartie.MaterielInsuffisant: txt = "Plus assez de pièces pour faire mat : partie nulle."; break;
                case FinPartie.Abandon: txt = "Abandon. "; break;
                default: return;
            }
            if (g != 0)
            {
                if (contreOrdi) txt += g == humain ? "Vous avez gagné, bravo !" : "L'ordinateur a gagné.";
                else txt += "Les " + NomCouleur(g) + " gagnent.";
            }
            txt += " Ctrl+N pour rejouer.";
            if (sons)
            {
                if (g == 0) Bips.Nulle();
                else if (!contreOrdi || g == humain) Bips.Victoire();
                else Bips.Defaite();
            }
            Parole.Dire(txt, false);
            Rafraichir();
            try { if (File.Exists(FichierSauvegarde)) File.Delete(FichierSauvegarde); } catch { }
        }

        void AnnulerCoup()
        {
            if (jeu == TypeJeu.Aucun) return;
            int nb = jeu == TypeJeu.Echecs ? ech.Joues.Count : dam.Joues.Count;
            if (nb == 0) { Parole.Dire("Aucun coup à annuler."); return; }
            generation++;
            reflechit = false;
            Func<bool> annuler = () => jeu == TypeJeu.Echecs ? ech.Annuler() : dam.Annuler();
            annuler();
            int annules = 1;
            if (contreOrdi) while (Trait != humain && annuler()) annules++;
            Deselectionner();
            Rafraichir();
            Parole.Dire((annules == 1 ? "Un coup annulé. " : annules + " coups annulés. ") + (contreOrdi ? (Trait == humain ? "À vous de jouer." : "") : "Aux " + NomCouleur(Trait) + " de jouer."));
            Verifier();
        }

        void Abandonner()
        {
            if (jeu == TypeJeu.Aucun || Fin != FinPartie.EnCours) return;
            if (MessageBox.Show(this, "Voulez-vous vraiment abandonner la partie ?", "Abandonner", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            generation++; reflechit = false;
            int perdant = contreOrdi ? humain : Trait;
            if (jeu == TypeJeu.Echecs) { ech.Fin = FinPartie.Abandon; ech.Gagnant = -perdant; }
            else { dam.Fin = FinPartie.Abandon; dam.Gagnant = -perdant; }
            AnnoncerFin();
        }

        void Retourner()
        {
            if (jeu == TypeJeu.Aucun) return;
            int s = jeu == TypeJeu.Echecs ? CaseCurseurEchecs : CaseCurseurDames;
            retourne = !retourne;
            PreparerAffichage();
            if (jeu == TypeJeu.Echecs) PlacerEchecs(s); else PlacerDames(s);
            Parole.Dire("Plateau retourné : les " + (retourne ? "noirs" : "blancs") + " sont en bas. Flèche haut va vers les " + (retourne ? "blancs" : "noirs") + ". " + DecrireCurseur());
        }

        void Conseil()
        {
            if (!HumainPeutJouer(true)) return;
            Parole.Dire("Je cherche un bon coup…");
            reflechit = true;
            int gen = generation;
            var t = jeu;
            Echecs copieE = t == TypeJeu.Echecs ? ech.CopiePosition() : null;
            Dames copieD = t == TypeJeu.Dames ? dam.CopiePosition() : null;
            new Thread(() =>
            {
                string txt;
                try
                {
                    if (t == TypeJeu.Echecs) { var c = new IAEchecs().Choisir(copieE, 4, 2500); txt = "Conseil : " + copieE.Decrire(c) + "."; }
                    else { var c = new IADames().Choisir(copieD, 3, 2500); txt = "Conseil : " + copieD.Decrire(c) + "."; }
                }
                catch { txt = "Pas de conseil disponible."; }
                try { BeginInvoke(new Action(() => { if (gen != generation) return; reflechit = false; Parole.Dire(txt); })); } catch { }
            }) { IsBackground = true }.Start();
        }

        // ================= Informations =================

        string EtatPartie()
        {
            if (jeu == TypeJeu.Aucun) return "Aucune partie en cours. Alt ou F10 pour ouvrir le menu.";
            var desc = jeu == TypeJeu.Echecs ? ech.Descriptions : dam.Descriptions;
            string s = Presentation();
            s += " Coup " + (desc.Count / 2 + 1) + ".";
            if (Fin != FinPartie.EnCours) s += " La partie est terminée.";
            else if (reflechit) s += " L'ordinateur réfléchit.";
            else if (contreOrdi) s += Trait == humain ? " C'est à vous de jouer." : " C'est à l'ordinateur de jouer.";
            else s += " Aux " + NomCouleur(Trait) + " de jouer.";
            if (desc.Count > 0) s += " Dernier coup, " + NomCouleur(desc.Count % 2 == 1 ? 1 : -1) + " : " + desc[desc.Count - 1] + ".";
            if (jeu == TypeJeu.Echecs && Fin == FinPartie.EnCours && ech.EnEchec(ech.Trait)) s += " Le roi " + (ech.Trait > 0 ? "blanc" : "noir") + " est en échec.";
            if (jeu == TypeJeu.Dames && Fin == FinPartie.EnCours)
            {
                var l = dam.Legaux();
                if (l.Count > 0 && l[0].Prises.Count > 0) s += " Prise obligatoire.";
            }
            if (selEchecs >= 0) s += " Pièce sélectionnée : " + Echecs.NomCase(selEchecs) + ".";
            if (selDames != 0) s += " Pièce sélectionnée : " + selDames + ".";
            return s;
        }

        string ListerPieces(int coul)
        {
            if (jeu == TypeJeu.Aucun) return "";
            string camp = coul > 0 ? "Blancs" : "Noirs";
            if (jeu == TypeJeu.Echecs)
            {
                var parties = new List<string>();
                int total = 0;
                foreach (int t in new[] { 6, 5, 4, 3, 2, 1 })
                {
                    var cases = Enumerable.Range(0, 64).Where(s => ech.P[s] == coul * t).Select(Echecs.NomCase).ToList();
                    if (cases.Count == 0) continue;
                    total += cases.Count;
                    string nom = Echecs.NomPiece(t);
                    if (cases.Count > 1) nom += "s";
                    parties.Add(nom + " " + (cases.Count == 1 ? cases[0] : string.Join(", ", cases.Take(cases.Count - 1)) + " et " + cases.Last()));
                }
                return camp + ", " + total + " pièce" + (total > 1 ? "s" : "") + " : " + string.Join(" ; ", parties) + ".";
            }
            var pions = Enumerable.Range(1, 50).Where(n => dam.C[n] == coul).ToList();
            var dames = Enumerable.Range(1, 50).Where(n => dam.C[n] == coul * 2).ToList();
            string r = camp + " : ";
            r += pions.Count == 0 ? "aucun pion" : pions.Count + (pions.Count > 1 ? " pions, en " : " pion, en ") + Dames.Liste(pions);
            if (dames.Count > 0) r += " ; " + dames.Count + (dames.Count > 1 ? " dames, en " : " dame, en ") + Dames.Liste(dames);
            return r + ".";
        }

        string CoupsCase()
        {
            if (jeu == TypeJeu.Aucun) return "";
            if (jeu == TypeJeu.Echecs)
            {
                int s = selEchecs >= 0 ? selEchecs : CaseCurseurEchecs;
                var l = ech.Legaux();
                if (ech.P[s] * ech.Trait > 0)
                {
                    var cibles = l.Where(c => c.De == s).Select(c => c.A).Distinct().ToList();
                    string nom = Echecs.Majuscule(Echecs.NomPiece(ech.P[s])) + " " + Echecs.NomCase(s);
                    return cibles.Count == 0 ? nom + " ne peut pas bouger." : nom + " peut aller en " + string.Join(", ", cibles.Select(Echecs.NomCase)) + ".";
                }
                var vers = l.Where(c => c.A == s).Select(c => c.De).Distinct().ToList();
                if (vers.Count == 0) return "Aucune pièce " + (ech.Trait > 0 ? "blanche" : "noire") + " ne peut aller en " + Echecs.NomCase(s) + ".";
                return "Peuvent aller en " + Echecs.NomCase(s) + " : " + string.Join(", ", vers.Select(x => Echecs.NomPiece(ech.P[x]) + " " + Echecs.NomCase(x))) + ".";
            }
            int n = selDames != 0 ? selDames : CaseCurseurDames;
            if (n == 0) return "Case claire : aucune pièce ne s'y pose.";
            var ld = dam.Legaux();
            if (dam.C[n] * dam.Trait > 0)
            {
                var cs = ld.Where(c => c.De == n).ToList();
                string nom = (Math.Abs(dam.C[n]) == 1 ? "Pion " : "Dame ") + n;
                if (cs.Count == 0)
                    return nom + " ne peut pas bouger." + (ld.Count > 0 && ld[0].Prises.Count > 0 ? " Prise obligatoire avec une autre pièce." : "");
                if (cs[0].Prises.Count == 0) return nom + " peut aller en " + Dames.Liste(cs.Select(c => c.A).Distinct().ToList()) + ".";
                return "Prises possibles. " + string.Join(". ", cs.Select(c => dam.Decrire(c))) + ".";
            }
            var de = ld.Where(c => c.A == n).Select(c => c.De).Distinct().ToList();
            if (de.Count == 0) return "Aucune pièce " + (dam.Trait > 0 ? "blanche" : "noire") + " ne peut aller en " + n + ".";
            return "Peuvent aller en " + n + " : " + Dames.Liste(de) + ".";
        }

        string CouleurCase()
        {
            if (jeu == TypeJeu.Echecs)
            {
                int s = CaseCurseurEchecs;
                bool noire = (s / 8 + s % 8) % 2 == 0;      // a1 est une case noire
                return Echecs.NomCase(s) + ", case " + (noire ? "noire" : "blanche") + ".";
            }
            if (jeu == TypeJeu.Dames)
            {
                int n = CaseCurseurDames;
                return n != 0 ? n + ", case foncée. Aux dames, on ne joue que sur les cases foncées." : "Case claire : on n'y joue pas aux dames.";
            }
            return "";
        }

        string LireRangee()
        {
            if (jeu == TypeJeu.Echecs)
            {
                int rang = CaseCurseurEchecs / 8;
                var occ = Enumerable.Range(0, 8).Select(c => rang * 8 + c).Where(s => ech.P[s] != 0).Select(s => Echecs.NomPieceComplet(ech.P[s]) + " " + Echecs.NomCase(s)).ToList();
                return "Rangée " + (rang + 1) + " : " + (occ.Count == 0 ? "vide." : string.Join(", ", occ) + (occ.Count < 8 ? ". Le reste est vide." : "."));
            }
            if (jeu == TypeJeu.Dames)
            {
                int n = CaseCurseurDames; if (n == 0) n = CaseDames(damier.Ligne, damier.Colonne == 0 ? 1 : damier.Colonne - 1);
                int debut = Dames.Ligne(n) * 5 + 1;
                var occ = Enumerable.Range(debut, 5).Where(x => dam.C[x] != 0).Select(x => Dames.NomPiece(dam.C[x]) + " " + x).ToList();
                return "Rangée de " + debut + " à " + (debut + 4) + " : " + (occ.Count == 0 ? "vide." : string.Join(", ", occ) + (occ.Count < 5 ? ". Le reste est vide." : "."));
            }
            return "";
        }

        string LireColonne()
        {
            if (jeu == TypeJeu.Echecs)
            {
                int col = CaseCurseurEchecs % 8;
                var occ = Enumerable.Range(0, 8).Select(r => r * 8 + col).Where(s => ech.P[s] != 0).Select(s => Echecs.NomPieceComplet(ech.P[s]) + " " + Echecs.NomCase(s)).ToList();
                return "Colonne " + (char)('a' + col) + " : " + (occ.Count == 0 ? "vide." : string.Join(", ", occ) + (occ.Count < 8 ? ". Le reste est vide." : "."));
            }
            if (jeu == TypeJeu.Dames)
            {
                int n = CaseCurseurDames;
                if (n == 0) return "Placez-vous sur une case foncée.";
                // diagonale montante (bas-gauche vers haut-droite) puis descendante (haut-gauche vers bas-droite), vues des blancs
                Func<int, int, List<int>> diag = (d1, d2) =>
                {
                    var r = new List<int>();
                    int x = n; while (Dames.Voisin[x, d1] != 0) x = Dames.Voisin[x, d1];
                    for (; x != 0; x = Dames.Voisin[x, d2]) r.Add(x);
                    return r;
                };
                Func<List<int>, string> lire = cases =>
                {
                    var occ = cases.Where(x => dam.C[x] != 0).Select(x => Dames.NomPiece(dam.C[x]) + " " + x).ToList();
                    return "de " + cases.First() + " à " + cases.Last() + " : " + (occ.Count == 0 ? "vide" : string.Join(", ", occ));
                };
                return "Diagonale " + lire(diag(2, 1)) + ". Diagonale " + lire(diag(0, 3)) + ".";
            }
            return "";
        }

        string Bilan()
        {
            if (jeu == TypeJeu.Echecs)
            {
                int[] init = { 0, 8, 2, 2, 2, 1, 1 };
                int[] val = { 0, 1, 3, 3, 5, 9, 0 };
                Func<int, string> manque = coul =>
                {
                    var l = new List<string>();
                    for (int t = 5; t >= 1; t--)
                    {
                        int n = init[t] - Enumerable.Range(0, 64).Count(s => ech.P[s] == coul * t);
                        if (n > 0) l.Add(n + " " + Echecs.NomPiece(t) + (n > 1 ? "s" : ""));
                    }
                    return l.Count == 0 ? "aucune" : string.Join(", ", l);
                };
                Func<int, int> points = coul => Enumerable.Range(0, 64).Where(s => ech.P[s] * coul > 0).Sum(s => val[Math.Abs(ech.P[s])]);
                int pb = points(1), pn = points(-1);
                string av = pb == pn ? "Égalité de matériel." : (pb > pn ? "Les blancs" : "Les noirs") + " ont " + Math.Abs(pb - pn) + " point" + (Math.Abs(pb - pn) > 1 ? "s" : "") + " d'avance.";
                return "Pièces blanches prises : " + manque(1) + ". Pièces noires prises : " + manque(-1) + ". " + av;
            }
            if (jeu == TypeJeu.Dames)
            {
                Func<int, string> camp = coul =>
                {
                    int p = dam.Compter(coul), d = dam.Compter(2 * coul);
                    return p + " pion" + (p > 1 ? "s" : "") + (d > 0 ? " et " + d + " dame" + (d > 1 ? "s" : "") : "");
                };
                return "Blancs : " + camp(1) + ". Noirs : " + camp(-1) + ".";
            }
            return "";
        }

        string Menaces()
        {
            if (jeu == TypeJeu.Echecs)
            {
                int s = CaseCurseurEchecs;
                Func<int, string> qui = coul =>
                {
                    var a = ech.Attaquants(s, coul);
                    return a.Count == 0 ? "personne" : string.Join(", ", a.Select(x => Echecs.NomPiece(ech.P[x]) + " " + Echecs.NomCase(x)));
                };
                return Echecs.NomCase(s) + ". Contrôlée par les blancs : " + qui(1) + ". Par les noirs : " + qui(-1) + ".";
            }
            if (jeu == TypeJeu.Dames)
            {
                var l = dam.Legaux();
                if (l.Count == 0) return "Aucun coup possible.";
                return l.Count + " coup" + (l.Count > 1 ? "s" : "") + " possible" + (l.Count > 1 ? "s" : "") + " pour les " + NomCouleur(dam.Trait) + " : " + string.Join(", ", l.Select(c => c.Notation())) + ".";
            }
            return "";
        }

        // ================= Affichage =================

        void Rafraichir()
        {
            liste.BeginUpdate();
            liste.Items.Clear();
            if (jeu == TypeJeu.Echecs)
                for (int i = 0; i < ech.Descriptions.Count; i++)
                    liste.Items.Add((i / 2 + 1) + ". " + (i % 2 == 0 ? "Blancs" : "Noirs") + " : " + ech.Descriptions[i] + " (" + ech.Notations[i] + ")");
            else if (jeu == TypeJeu.Dames)
                for (int i = 0; i < dam.Descriptions.Count; i++)
                    liste.Items.Add((i / 2 + 1) + ". " + (i % 2 == 0 ? "Blancs" : "Noirs") + " : " + dam.Descriptions[i] + " (" + dam.Joues[i].Notation() + ")");
            if (liste.Items.Count > 0) liste.SelectedIndex = liste.Items.Count - 1;
            liste.EndUpdate();
            string e = "";
            if (jeu != TypeJeu.Aucun)
            {
                e = Presentation();
                e += Fin != FinPartie.EnCours ? "  Partie terminée." : "  Trait aux " + NomCouleur(Trait) + ".";
            }
            etat.Text = e;
            damier.Invalidate();
        }

        // ================= Sauvegarde =================

        string FichierSauvegarde { get { return Path.Combine(dossierDonnees, "partie.txt"); } }
        string FichierOptions { get { return Path.Combine(dossierDonnees, "options.txt"); } }

        bool PartieEnCours()
        {
            if (jeu == TypeJeu.Aucun || Fin != FinPartie.EnCours) return false;
            return (jeu == TypeJeu.Echecs ? ech.Joues.Count : dam.Joues.Count) > 0;
        }

        void Sauvegarder(bool annoncer)
        {
            if (jeu == TypeJeu.Aucun) { if (annoncer) Parole.Dire("Aucune partie à sauvegarder."); return; }
            try
            {
                Directory.CreateDirectory(dossierDonnees);
                var coups = jeu == TypeJeu.Echecs ? ech.Joues.Select(c => c.Uci()) : dam.Joues.Select(c => c.Notation());
                File.WriteAllLines(FichierSauvegarde, new[]
                {
                    "jeu=" + (jeu == TypeJeu.Echecs ? "echecs" : "dames"),
                    "ordi=" + (contreOrdi ? 1 : 0),
                    "niveau=" + niveau,
                    "humain=" + humain,
                    "retourne=" + (retourne ? 1 : 0),
                    "coups=" + string.Join(" ", coups)
                });
                if (annoncer) Parole.Dire("Partie sauvegardée.");
            }
            catch (Exception ex) { if (annoncer) Parole.Dire("Impossible de sauvegarder : " + ex.Message); }
        }

        void Reprendre(bool annoncer)
        {
            if (!File.Exists(FichierSauvegarde)) { if (annoncer) Parole.Dire("Aucune partie sauvegardée."); return; }
            try
            {
                var d = File.ReadAllLines(FichierSauvegarde).Where(l => l.Contains("=")).ToDictionary(l => l.Substring(0, l.IndexOf('=')), l => l.Substring(l.IndexOf('=') + 1));
                generation++; reflechit = false;
                jeu = d["jeu"] == "echecs" ? TypeJeu.Echecs : TypeJeu.Dames;
                contreOrdi = d["ordi"] == "1";
                niveau = int.Parse(d["niveau"]);
                humain = int.Parse(d["humain"]);
                retourne = d["retourne"] == "1";
                var coups = d["coups"].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (jeu == TypeJeu.Echecs)
                {
                    ech = new Echecs(); dam = null;
                    foreach (var u in coups) { var c = ech.Trouver(u); if (c == null) break; ech.Jouer(c.Value); }
                }
                else
                {
                    dam = new Dames(); ech = null;
                    foreach (var u in coups) { var c = dam.Trouver(u); if (c == null) break; dam.Jouer(c); }
                }
                PreparerAffichage();
                PlacerCurseurDepart();
                if (sons) Bips.Nouveau();
                Parole.Dire("Partie reprise. " + EtatPartie() + " " + DecrireCurseur());
                Verifier();
            }
            catch (Exception ex) { Parole.Dire("Impossible de reprendre la partie : " + ex.Message); }
        }

        void LireOptions()
        {
            try
            {
                if (!File.Exists(FichierOptions)) return;
                foreach (var l in File.ReadAllLines(FichierOptions))
                {
                    int i = l.IndexOf('='); if (i < 0) continue;
                    string k = l.Substring(0, i), v = l.Substring(i + 1);
                    if (k == "couleur") int.TryParse(v, out couleurPref);
                    if (k == "sons") sons = v == "1";
                    if (k == "piece") pieceDabord = v == "1";
                }
            }
            catch { }
        }

        void EcrireOptions()
        {
            try
            {
                Directory.CreateDirectory(dossierDonnees);
                File.WriteAllLines(FichierOptions, new[] { "couleur=" + couleurPref, "sons=" + (sons ? 1 : 0), "piece=" + (pieceDabord ? 1 : 0) });
            }
            catch { }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (PartieEnCours())
            {
                var r = MessageBox.Show(this, "Voulez-vous sauvegarder la partie en cours avant de quitter ?", "Quitter", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (r == DialogResult.Cancel) { e.Cancel = true; return; }
                if (r == DialogResult.Yes) Sauvegarder(false);
            }
            base.OnFormClosing(e);
        }
    }
}
