using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace EchecsDames
{
    /// <summary>Un coup de dames : case de départ, case d'arrivée, cases traversées et pièces prises.</summary>
    public class CoupDames
    {
        public int De, A;
        public List<int> Chemin = new List<int>();   // cases d'arrêt successives, la dernière est A
        public List<int> Prises = new List<int>();
        public bool Egal(CoupDames c) { return De == c.De && A == c.A && Prises.Count == c.Prises.Count && !Prises.Except(c.Prises).Any(); }
        public string Notation()
        {
            if (Prises.Count == 0) return De + "-" + A;
            return De + "x" + string.Join("x", Chemin);
        }
    }

    /// <summary>
    /// Dames internationales sur 100 cases (cases foncées numérotées de 1 à 50).
    /// Les blancs, en bas sur les cases 31 à 50, commencent. Prise obligatoire et majoritaire,
    /// le pion prend aussi en arrière, la dame est volante, rafle à la turque.
    /// Pièces : 1 pion blanc, 2 dame blanche, -1 pion noir, -2 dame noire.
    /// </summary>
    public class Dames
    {
        public int[] C = new int[51];
        public int Trait = 1;
        public readonly List<CoupDames> Joues = new List<CoupDames>();
        public readonly List<string> Descriptions = new List<string>();
        readonly List<string> positions = new List<string>();
        readonly Stack<int[]> pile = new Stack<int[]>();
        readonly Stack<int> pileCalme = new Stack<int>();
        public int CoupsDames;             // demi-coups de dames sans prise ni mouvement de pion
        public FinPartie Fin = FinPartie.EnCours;
        public int Gagnant;

        // Voisin[case, direction] : 0 haut-gauche, 1 haut-droite, 2 bas-gauche, 3 bas-droite (vu des blancs) ; 0 = hors du damier
        public static readonly int[,] Voisin = new int[51, 4];
        static readonly int[] DL = { -1, -1, 1, 1 }, DC = { -1, 1, -1, 1 };

        static Dames()
        {
            for (int n = 1; n <= 50; n++)
            {
                int l, c; Coord(n, out l, out c);
                for (int d = 0; d < 4; d++) Voisin[n, d] = Numero(l + DL[d], c + DC[d]);
            }
        }

        /// <summary>Ligne 0 en haut (côté noir), colonne 0 à gauche (vu des blancs).</summary>
        public static void Coord(int n, out int l, out int c)
        {
            l = (n - 1) / 5;
            int k = (n - 1) % 5;
            c = l % 2 == 0 ? 2 * k + 1 : 2 * k;
        }
        public static int Numero(int l, int c)
        {
            if (l < 0 || l > 9 || c < 0 || c > 9 || (l + c) % 2 == 0) return 0;
            return l * 5 + c / 2 + 1;
        }
        public static int Ligne(int n) { return (n - 1) / 5; }

        public Dames() { Initialiser(); }

        public void Initialiser()
        {
            Array.Clear(C, 0, 51);
            for (int n = 1; n <= 20; n++) C[n] = -1;
            for (int n = 31; n <= 50; n++) C[n] = 1;
            Trait = 1; CoupsDames = 0;
            Joues.Clear(); Descriptions.Clear(); positions.Clear(); pile.Clear(); pileCalme.Clear();
            positions.Add(Cle());
            Fin = FinPartie.EnCours;
        }

        string Cle() { return Trait + ":" + string.Join(",", C); }

        // ---------- Génération ----------
        public List<CoupDames> Legaux()
        {
            var prises = new List<CoupDames>();
            int max = 0;
            for (int n = 1; n <= 50; n++)
            {
                if (C[n] * Trait <= 0) continue;
                var pris = new List<int>(); var chemin = new List<int>();
                ChercherPrises(n, n, Math.Abs(C[n]) == 2, pris, chemin, prises, ref max);
            }
            if (prises.Count > 0)
            {
                var r = new List<CoupDames>();
                foreach (var c in prises.Where(x => x.Prises.Count == max))
                    if (!r.Any(x => x.Egal(c))) r.Add(c);
                return r;
            }
            var simples = new List<CoupDames>();
            for (int n = 1; n <= 50; n++)
            {
                int p = C[n];
                if (p * Trait <= 0) continue;
                if (Math.Abs(p) == 1)
                {
                    int d0 = Trait > 0 ? 0 : 2;
                    for (int d = d0; d < d0 + 2; d++)
                    {
                        int v = Voisin[n, d];
                        if (v != 0 && C[v] == 0) simples.Add(Simple(n, v));
                    }
                }
                else
                {
                    for (int d = 0; d < 4; d++)
                        for (int v = Voisin[n, d]; v != 0 && C[v] == 0; v = Voisin[v, d]) simples.Add(Simple(n, v));
                }
            }
            return simples;
        }

        static CoupDames Simple(int de, int a)
        {
            var c = new CoupDames { De = de, A = a };
            c.Chemin.Add(a);
            return c;
        }

        void ChercherPrises(int origine, int ici, bool dame, List<int> pris, List<int> chemin, List<CoupDames> res, ref int max)
        {
            bool suite = false;
            for (int d = 0; d < 4; d++)
            {
                int v = Voisin[ici, d];
                if (dame) while (v != 0 && Libre(v, origine)) v = Voisin[v, d];
                if (v == 0 || C[v] * Trait >= 0 || pris.Contains(v)) continue;
                // v : pièce adverse pas encore prise (les pièces prises restent sur le damier jusqu'à la fin de la rafle)
                int atterrir = Voisin[v, d];
                while (atterrir != 0 && Libre(atterrir, origine))
                {
                    suite = true;
                    pris.Add(v); chemin.Add(atterrir);
                    ChercherPrises(origine, atterrir, dame, pris, chemin, res, ref max);
                    pris.RemoveAt(pris.Count - 1); chemin.RemoveAt(chemin.Count - 1);
                    if (!dame) break;
                    atterrir = Voisin[atterrir, d];
                }
            }
            if (!suite && pris.Count > 0 && pris.Count >= max)
            {
                max = pris.Count;
                res.Add(new CoupDames { De = origine, A = ici, Chemin = new List<int>(chemin), Prises = new List<int>(pris) });
            }
        }

        bool Libre(int n, int origine) { return C[n] == 0 || n == origine; }

        // ---------- Jouer ----------
        public void Faire(CoupDames c)
        {
            var sauve = new int[c.Prises.Count + 1];
            sauve[0] = C[c.De];
            for (int i = 0; i < c.Prises.Count; i++) { sauve[i + 1] = C[c.Prises[i]]; C[c.Prises[i]] = 0; }
            pile.Push(sauve);
            pileCalme.Push(CoupsDames);
            int p = C[c.De];
            C[c.De] = 0;
            if (Math.Abs(p) == 1 && Ligne(c.A) == (p > 0 ? 0 : 9)) p *= 2;
            C[c.A] = p;
            CoupsDames = (Math.Abs(sauve[0]) == 2 && c.Prises.Count == 0) ? CoupsDames + 1 : 0;
            Trait = -Trait;
        }

        public void Defaire(CoupDames c)
        {
            Trait = -Trait;
            var sauve = pile.Pop();
            CoupsDames = pileCalme.Pop();
            C[c.A] = 0;
            C[c.De] = sauve[0];
            for (int i = 0; i < c.Prises.Count; i++) C[c.Prises[i]] = sauve[i + 1];
        }

        public string Jouer(CoupDames c)
        {
            string desc = Decrire(c);
            Descriptions.Add(desc);
            Faire(c);
            Joues.Add(c);
            positions.Add(Cle());
            Fin = CalculerFin();
            return desc;
        }

        public bool Annuler()
        {
            if (Joues.Count == 0) return false;
            var c = Joues[Joues.Count - 1];
            Defaire(c);
            Joues.RemoveAt(Joues.Count - 1);
            Descriptions.RemoveAt(Descriptions.Count - 1);
            positions.RemoveAt(positions.Count - 1);
            Fin = FinPartie.EnCours;
            return true;
        }

        FinPartie CalculerFin()
        {
            Gagnant = 0;
            if (Legaux().Count == 0) { Gagnant = -Trait; return FinPartie.Mat; }
            if (CoupsDames >= 50) return FinPartie.CinquanteCoups;      // 25 coups de chaque côté, seulement des dames
            string k = positions[positions.Count - 1];
            if (positions.Count(x => x == k) >= 3) return FinPartie.Repetition;
            return FinPartie.EnCours;
        }

        public CoupDames Trouver(string notation)
        {
            return Legaux().FirstOrDefault(c => c.Notation() == notation);
        }

        // ---------- Textes ----------
        public static string NomPiece(int p)
        {
            if (p == 0) return "vide";
            return Math.Abs(p) == 1 ? (p > 0 ? "pion blanc" : "pion noir") : (p > 0 ? "dame blanche" : "dame noire");
        }

        public static string Liste(List<int> l)
        {
            if (l.Count == 1) return l[0].ToString();
            return string.Join(", ", l.Take(l.Count - 1)) + " et " + l[l.Count - 1];
        }

        public string Decrire(CoupDames c)
        {
            int p = C[c.De];
            string s = (Math.Abs(p) == 1 ? "Pion " : "Dame ") + c.De;
            if (c.Prises.Count == 0) s += " en " + c.A;
            else
            {
                s += " prend " + Liste(c.Prises);
                if (c.Chemin.Count > 1) s += ", passe par " + Liste(c.Chemin.Take(c.Chemin.Count - 1).ToList());
                s += ", arrive en " + c.A;
            }
            if (Math.Abs(p) == 1 && Ligne(c.A) == (p > 0 ? 0 : 9)) s += ", devient dame";
            return s;
        }

        public int Compter(int piece) { int n = 0; for (int i = 1; i <= 50; i++) if (C[i] == piece) n++; return n; }

        public Dames CopiePosition()
        {
            var d = new Dames();
            Array.Copy(C, d.C, 51);
            d.Trait = Trait; d.CoupsDames = CoupsDames;
            return d;
        }

        public long Perft(int prof)
        {
            if (prof == 0) return 1;
            long n = 0;
            foreach (var c in Legaux()) { Faire(c); n += Perft(prof - 1); Defaire(c); }
            return n;
        }
    }

    public class IADames
    {
        const int Gagne = 100000;
        readonly Random rnd = new Random();
        Dames d;
        Stopwatch chrono;
        long limite, noeuds;
        bool stop;

        public static int Evaluer(Dames d)
        {
            int s = 0, pions = 0;
            for (int n = 1; n <= 50; n++) if (Math.Abs(d.C[n]) == 1) pions++;
            for (int n = 1; n <= 50; n++)
            {
                int p = d.C[n];
                if (p == 0) continue;
                int l, c; Dames.Coord(n, out l, out c);
                int v;
                if (Math.Abs(p) == 2) v = 330;
                else
                {
                    int avance = p > 0 ? 9 - l : l;          // 0 à 9
                    v = 100 + avance * (pions < 16 ? 6 : 3);
                    if (c >= 3 && c <= 6) v += 6;             // centre
                    if (c == 0 || c == 9) v -= 4;             // bords
                    if ((p > 0 && l == 9) || (p < 0 && l == 0)) v += 8;   // garder la base
                }
                s += p > 0 ? v : -v;
            }
            return s * d.Trait;
        }

        /// <summary>Choisit un coup. niveau : 1 débutant, 2 moyen, 3 expert.</summary>
        public CoupDames Choisir(Dames partie, int niveau, int tempsMax = 0)
        {
            d = partie.CopiePosition();
            var coups = d.Legaux();
            if (coups.Count == 1) return coups[0];
            chrono = Stopwatch.StartNew(); stop = false; noeuds = 0;

            if (niveau == 1)
            {
                limite = 10000;
                var notes = coups.Select(c => { d.Faire(c); int v = -Recherche(1, -Gagne, Gagne, 1); d.Defaire(c); return new { c, v = v + rnd.Next(-120, 121) }; }).ToList();
                return notes.OrderByDescending(x => x.v).First().c;
            }

            limite = tempsMax > 0 ? tempsMax : niveau == 2 ? 1200 : 4000;
            int profMax = niveau == 2 ? 4 : 40;
            var ordre = coups.OrderBy(x => rnd.Next()).ToList();
            CoupDames meilleur = ordre[0];
            for (int prof = 1; prof <= profMax; prof++)
            {
                int alpha = -Gagne - 1;
                CoupDames m = ordre[0];
                var sc = new List<KeyValuePair<CoupDames, int>>();
                foreach (var c in ordre)
                {
                    d.Faire(c);
                    int borne = niveau == 2 ? alpha - 20 : alpha;
                    int v = -Recherche(prof - 1, -Gagne - 1, -borne, 1);
                    d.Defaire(c);
                    if (stop) break;
                    sc.Add(new KeyValuePair<CoupDames, int>(c, v));
                    if (v > alpha) { alpha = v; m = c; }
                }
                if (stop && sc.Count == 0) break;
                meilleur = m;
                if (niveau == 2 && sc.Count == ordre.Count)
                {
                    var proches = sc.Where(x => x.Value > alpha - 20).Select(x => x.Key).ToList();
                    meilleur = proches[rnd.Next(proches.Count)];
                }
                if (stop) break;
                ordre = sc.OrderByDescending(x => x.Value).Select(x => x.Key).Concat(ordre.Skip(sc.Count)).ToList();
                if (Math.Abs(alpha) > Gagne - 200) break;
                if (chrono.ElapsedMilliseconds > limite / 2) break;
            }
            return meilleur;
        }

        int Recherche(int prof, int alpha, int beta, int ply)
        {
            if ((++noeuds & 1023) == 0 && chrono.ElapsedMilliseconds > limite) stop = true;
            if (stop) return 0;
            var coups = d.Legaux();
            if (coups.Count == 0) return -Gagne + ply;
            bool prise = coups[0].Prises.Count > 0;
            // on ne s'arrête pas au milieu d'un échange
            if (prof <= 0 && !prise) return Evaluer(d);
            if (ply > 60) return Evaluer(d);
            foreach (var c in coups)
            {
                d.Faire(c);
                int v = -Recherche(prof - 1, -beta, -alpha, ply + 1);
                d.Defaire(c);
                if (stop) return 0;
                if (v >= beta) return beta;
                if (v > alpha) alpha = v;
            }
            return alpha;
        }
    }
}
