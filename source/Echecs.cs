using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;

namespace EchecsDames
{
    /// <summary>Un coup d'échecs. Les cases vont de 0 (a1) à 63 (h8).</summary>
    public struct CoupEchecs
    {
        public int De, A;
        public int Promo;      // type de pièce de promotion (2 à 5), 0 sinon
        public int Drapeau;    // 0 normal, 1 prise en passant, 2 roque, 3 double pas
        public CoupEchecs(int de, int a, int promo = 0, int drapeau = 0) { De = de; A = a; Promo = promo; Drapeau = drapeau; }
        public bool Egal(CoupEchecs c) { return De == c.De && A == c.A && Promo == c.Promo; }
        public string Uci()
        {
            string s = Echecs.NomCase(De) + Echecs.NomCase(A);
            if (Promo != 0) s += "  nbrq"[Promo];
            return s;
        }
    }

    public enum FinPartie { EnCours, Mat, Pat, CinquanteCoups, Repetition, MaterielInsuffisant, Abandon }

    /// <summary>
    /// Règles complètes des échecs : roque, prise en passant, promotion, échec et mat, pat,
    /// règle des cinquante coups, triple répétition, matériel insuffisant.
    /// Pièces : 1 pion, 2 cavalier, 3 fou, 4 tour, 5 dame, 6 roi ; positives pour les blancs, négatives pour les noirs.
    /// </summary>
    public class Echecs
    {
        public const int Pion = 1, Cavalier = 2, Fou = 3, Tour = 4, Dame = 5, Roi = 6;
        public int[] P = new int[64];
        public int Trait = 1;                 // 1 : les blancs jouent, -1 : les noirs
        public int Roques = 15;               // 1 petit roque blanc, 2 grand roque blanc, 4 petit roque noir, 8 grand roque noir
        public int EnPassant = -1;
        public int Demi;                      // demi-coups depuis la dernière prise ou le dernier coup de pion
        public int NumeroCoup = 1;
        public readonly int[] PosRoi = new int[2];   // [0] blanc, [1] noir
        public readonly List<CoupEchecs> Joues = new List<CoupEchecs>();
        public readonly List<string> Descriptions = new List<string>();
        public readonly List<string> Notations = new List<string>();
        readonly List<ulong> cles = new List<ulong>();
        public FinPartie Fin = FinPartie.EnCours;
        public int Gagnant;                   // 1 blancs, -1 noirs, 0 nulle

        struct Etat { public CoupEchecs C; public int Prise, Roques, EnPassant, Demi; public ulong Hash; }
        readonly Stack<Etat> pile = new Stack<Etat>();

        // ---------- Tables ----------
        static readonly int[][] Cav = new int[64][], RoiV = new int[64][];
        static readonly int[][][] Rayons = new int[64][][];
        static readonly ulong[,] Zob = new ulong[13, 64];
        static readonly ulong[] ZobRoque = new ulong[16], ZobEp = new ulong[8];
        static readonly ulong ZobTrait;
        static readonly int[] DirL = { 1, -1, 0, 0, 1, 1, -1, -1 }, DirC = { 0, 0, 1, -1, 1, -1, 1, -1 };

        static Echecs()
        {
            int[] kl = { 1, 2, 2, 1, -1, -2, -2, -1 }, kc = { 2, 1, -1, -2, -2, -1, 1, 2 };
            for (int s = 0; s < 64; s++)
            {
                int l = s / 8, c = s % 8;
                var a = new List<int>(); var r = new List<int>();
                for (int i = 0; i < 8; i++)
                {
                    int nl = l + kl[i], nc = c + kc[i];
                    if (nl >= 0 && nl < 8 && nc >= 0 && nc < 8) a.Add(nl * 8 + nc);
                    nl = l + DirL[i]; nc = c + DirC[i];
                    if (nl >= 0 && nl < 8 && nc >= 0 && nc < 8) r.Add(nl * 8 + nc);
                }
                Cav[s] = a.ToArray(); RoiV[s] = r.ToArray();
                Rayons[s] = new int[8][];
                for (int d = 0; d < 8; d++)
                {
                    var ray = new List<int>();
                    int nl = l + DirL[d], nc = c + DirC[d];
                    while (nl >= 0 && nl < 8 && nc >= 0 && nc < 8) { ray.Add(nl * 8 + nc); nl += DirL[d]; nc += DirC[d]; }
                    Rayons[s][d] = ray.ToArray();
                }
            }
            var rnd = new Random(20261031);
            Func<ulong> r64 = () => { var b = new byte[8]; rnd.NextBytes(b); return BitConverter.ToUInt64(b, 0); };
            for (int p = 0; p < 13; p++) for (int s = 0; s < 64; s++) Zob[p, s] = r64();
            for (int i = 0; i < 16; i++) ZobRoque[i] = r64();
            for (int i = 0; i < 8; i++) ZobEp[i] = r64();
            ZobTrait = r64();
        }

        public Echecs() { ChargerFen("rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1"); }

        public static string NomCase(int s) { return "" + (char)('a' + s % 8) + (char)('1' + s / 8); }

        public void ChargerFen(string fen)
        {
            Array.Clear(P, 0, 64);
            var t = fen.Split(' ');
            int l = 7, c = 0;
            foreach (char ch in t[0])
            {
                if (ch == '/') { l--; c = 0; continue; }
                if (char.IsDigit(ch)) { c += ch - '0'; continue; }
                int type = "pnbrqk".IndexOf(char.ToLower(ch)) + 1;
                P[l * 8 + c] = char.IsUpper(ch) ? type : -type;
                c++;
            }
            Trait = t.Length > 1 && t[1] == "b" ? -1 : 1;
            Roques = 0;
            if (t.Length > 2) foreach (char ch in t[2]) Roques |= ch == 'K' ? 1 : ch == 'Q' ? 2 : ch == 'k' ? 4 : ch == 'q' ? 8 : 0;
            EnPassant = t.Length > 3 && t[3] != "-" ? (t[3][1] - '1') * 8 + (t[3][0] - 'a') : -1;
            Demi = t.Length > 4 ? int.Parse(t[4]) : 0;
            NumeroCoup = t.Length > 5 ? int.Parse(t[5]) : 1;
            for (int s = 0; s < 64; s++) { if (P[s] == Roi) PosRoi[0] = s; if (P[s] == -Roi) PosRoi[1] = s; }
            Joues.Clear(); Descriptions.Clear(); Notations.Clear(); cles.Clear(); pile.Clear();
            Hash = Cle();
            cles.Add(Hash);
            Fin = FinPartie.EnCours;
        }

        public ulong Cle()
        {
            ulong k = 0;
            for (int s = 0; s < 64; s++) if (P[s] != 0) k ^= Zob[P[s] + 6, s];
            k ^= ZobRoque[Roques];
            if (EnPassant >= 0) k ^= ZobEp[EnPassant % 8];
            if (Trait < 0) k ^= ZobTrait;
            return k;
        }

        // ---------- Attaques ----------
        public bool Attaquee(int s, int coul)
        {
            int l = s / 8, c = s % 8;
            int lp = l - coul;          // un pion de couleur coul qui attaque s se trouve une rangée « derrière »
            if (lp >= 0 && lp < 8)
            {
                if (c > 0 && P[lp * 8 + c - 1] == coul * Pion) return true;
                if (c < 7 && P[lp * 8 + c + 1] == coul * Pion) return true;
            }
            foreach (int x in Cav[s]) if (P[x] == coul * Cavalier) return true;
            foreach (int x in RoiV[s]) if (P[x] == coul * Roi) return true;
            for (int d = 0; d < 8; d++)
            {
                foreach (int x in Rayons[s][d])
                {
                    int p = P[x];
                    if (p == 0) continue;
                    if (p * coul > 0)
                    {
                        int t = Math.Abs(p);
                        if (t == Dame || (d < 4 && t == Tour) || (d >= 4 && t == Fou)) return true;
                    }
                    break;
                }
            }
            return false;
        }

        /// <summary>Liste des cases d'où les pièces de couleur coul attaquent la case s.</summary>
        public List<int> Attaquants(int s, int coul)
        {
            var r = new List<int>();
            int l = s / 8, c = s % 8, lp = l - coul;
            if (lp >= 0 && lp < 8)
            {
                if (c > 0 && P[lp * 8 + c - 1] == coul * Pion) r.Add(lp * 8 + c - 1);
                if (c < 7 && P[lp * 8 + c + 1] == coul * Pion) r.Add(lp * 8 + c + 1);
            }
            foreach (int x in Cav[s]) if (P[x] == coul * Cavalier) r.Add(x);
            foreach (int x in RoiV[s]) if (P[x] == coul * Roi) r.Add(x);
            for (int d = 0; d < 8; d++)
                foreach (int x in Rayons[s][d])
                {
                    int p = P[x];
                    if (p == 0) continue;
                    if (p * coul > 0) { int t = Math.Abs(p); if (t == Dame || (d < 4 && t == Tour) || (d >= 4 && t == Fou)) r.Add(x); }
                    break;
                }
            return r;
        }

        public bool EnEchec(int coul) { return Attaquee(PosRoi[coul > 0 ? 0 : 1], -coul); }

        // ---------- Génération ----------
        public void Pseudo(List<CoupEchecs> l, bool prisesSeulement = false)
        {
            int co = Trait;
            for (int s = 0; s < 64; s++)
            {
                int p = P[s];
                if (p * co <= 0) continue;
                int t = Math.Abs(p);
                if (t == Pion)
                {
                    int av = co * 8, rang = s / 8, colonne = s % 8;
                    int dernier = co > 0 ? 7 : 0, depart = co > 0 ? 1 : 6;
                    int a = s + av;
                    if (P[a] == 0)
                    {
                        if (a / 8 == dernier) AjouterPromos(l, s, a);
                        else if (!prisesSeulement)
                        {
                            l.Add(new CoupEchecs(s, a));
                            if (rang == depart && P[a + av] == 0) l.Add(new CoupEchecs(s, a + av, 0, 3));
                        }
                    }
                    for (int dc = -1; dc <= 1; dc += 2)
                    {
                        int nc = colonne + dc;
                        if (nc < 0 || nc > 7) continue;
                        int b = s + av + dc;
                        if (P[b] * co < 0) { if (b / 8 == dernier) AjouterPromos(l, s, b); else l.Add(new CoupEchecs(s, b)); }
                        else if (b == EnPassant) l.Add(new CoupEchecs(s, b, 0, 1));
                    }
                }
                else if (t == Cavalier || t == Roi)
                {
                    foreach (int x in t == Cavalier ? Cav[s] : RoiV[s])
                    {
                        if (P[x] * co > 0) continue;
                        if (prisesSeulement && P[x] == 0) continue;
                        l.Add(new CoupEchecs(s, x));
                    }
                    if (t == Roi && !prisesSeulement) Roquer(l, s);
                }
                else
                {
                    int d0 = t == Fou ? 4 : 0, d1 = t == Tour ? 4 : 8;
                    for (int d = d0; d < d1; d++)
                        foreach (int x in Rayons[s][d])
                        {
                            if (P[x] == 0) { if (!prisesSeulement) l.Add(new CoupEchecs(s, x)); continue; }
                            if (P[x] * co < 0) l.Add(new CoupEchecs(s, x));
                            break;
                        }
                }
            }
        }

        static void AjouterPromos(List<CoupEchecs> l, int de, int a)
        {
            l.Add(new CoupEchecs(de, a, Dame)); l.Add(new CoupEchecs(de, a, Cavalier));
            l.Add(new CoupEchecs(de, a, Tour)); l.Add(new CoupEchecs(de, a, Fou));
        }

        void Roquer(List<CoupEchecs> l, int s)
        {
            int co = Trait;
            int base0 = co > 0 ? 0 : 56;
            if (s != base0 + 4) return;
            int petit = co > 0 ? 1 : 4, grand = co > 0 ? 2 : 8;
            if ((Roques & (petit | grand)) == 0) return;
            if (Attaquee(s, -co)) return;
            if ((Roques & petit) != 0 && P[base0 + 5] == 0 && P[base0 + 6] == 0 && P[base0 + 7] == co * Tour
                && !Attaquee(base0 + 5, -co) && !Attaquee(base0 + 6, -co))
                l.Add(new CoupEchecs(s, base0 + 6, 0, 2));
            if ((Roques & grand) != 0 && P[base0 + 3] == 0 && P[base0 + 2] == 0 && P[base0 + 1] == 0 && P[base0] == co * Tour
                && !Attaquee(base0 + 3, -co) && !Attaquee(base0 + 2, -co))
                l.Add(new CoupEchecs(s, base0 + 2, 0, 2));
        }

        public List<CoupEchecs> Legaux()
        {
            var ps = new List<CoupEchecs>(48);
            Pseudo(ps);
            var r = new List<CoupEchecs>(ps.Count);
            int co = Trait;
            foreach (var c in ps)
            {
                Faire(c);
                if (!EnEchec(co)) r.Add(c);
                Defaire();
            }
            return r;
        }

        // ---------- Jouer / défaire ----------
        static readonly int[] MasqueRoque = MasqueInit();
        static int[] MasqueInit()
        {
            var m = Enumerable.Repeat(15, 64).ToArray();
            m[0] &= ~2; m[7] &= ~1; m[4] &= ~3; m[56] &= ~8; m[63] &= ~4; m[60] &= ~12;
            return m;
        }

        public ulong Hash;                    // clé de position tenue à jour coup par coup
        public IList<ulong> HistoriqueCles { get { return cles; } }

        public void Faire(CoupEchecs c)
        {
            var e = new Etat { C = c, Prise = P[c.A], Roques = Roques, EnPassant = EnPassant, Demi = Demi, Hash = Hash };
            int p = P[c.De];
            ulong h = Hash ^ Zob[p + 6, c.De];
            if (c.Drapeau == 1)
            {
                int victime = c.A - Trait * 8;
                e.Prise = P[victime];
                h ^= Zob[e.Prise + 6, victime];
                P[victime] = 0;
            }
            else if (e.Prise != 0) h ^= Zob[e.Prise + 6, c.A];
            pile.Push(e);
            int np = c.Promo != 0 ? Trait * c.Promo : p;
            P[c.A] = np;
            h ^= Zob[np + 6, c.A];
            P[c.De] = 0;
            if (c.Drapeau == 2)
            {
                int t = Trait * Tour + 6;
                if (c.A % 8 == 6) { P[c.A - 1] = P[c.A + 1]; P[c.A + 1] = 0; h ^= Zob[t, c.A + 1] ^ Zob[t, c.A - 1]; }
                else { P[c.A + 1] = P[c.A - 2]; P[c.A - 2] = 0; h ^= Zob[t, c.A - 2] ^ Zob[t, c.A + 1]; }
            }
            if (Math.Abs(p) == Roi) PosRoi[Trait > 0 ? 0 : 1] = c.A;
            int r = Roques & MasqueRoque[c.De] & MasqueRoque[c.A];
            h ^= ZobRoque[Roques] ^ ZobRoque[r];
            Roques = r;
            if (EnPassant >= 0) h ^= ZobEp[EnPassant % 8];
            EnPassant = c.Drapeau == 3 ? (c.De + c.A) / 2 : -1;
            if (EnPassant >= 0) h ^= ZobEp[EnPassant % 8];
            Demi = (Math.Abs(p) == Pion || e.Prise != 0) ? 0 : Demi + 1;
            if (Trait < 0) NumeroCoup++;
            Trait = -Trait;
            Hash = h ^ ZobTrait;
        }

        public void Defaire()
        {
            var e = pile.Pop();
            var c = e.C;
            Trait = -Trait;
            if (Trait < 0) NumeroCoup--;
            int p = c.Promo != 0 ? Trait * Pion : P[c.A];
            P[c.De] = p;
            if (c.Drapeau == 1) { P[c.A] = 0; P[c.A - Trait * 8] = e.Prise; }
            else P[c.A] = e.Prise;
            if (c.Drapeau == 2)
            {
                if (c.A % 8 == 6) { P[c.A + 1] = P[c.A - 1]; P[c.A - 1] = 0; }
                else { P[c.A - 2] = P[c.A + 1]; P[c.A + 1] = 0; }
            }
            if (Math.Abs(p) == Roi) PosRoi[Trait > 0 ? 0 : 1] = c.De;
            Roques = e.Roques; EnPassant = e.EnPassant; Demi = e.Demi; Hash = e.Hash;
        }

        readonly Stack<ulong> pileNul = new Stack<ulong>();
        /// <summary>« Coup nul » : on passe son tour (utilisé seulement par l'ordinateur pour réfléchir plus vite).</summary>
        public void FaireNul()
        {
            pileNul.Push(Hash); pileNul.Push((ulong)(EnPassant + 1));
            if (EnPassant >= 0) Hash ^= ZobEp[EnPassant % 8];
            EnPassant = -1;
            Hash ^= ZobTrait;
            Trait = -Trait;
        }
        public void DefaireNul()
        {
            EnPassant = (int)pileNul.Pop() - 1;
            Hash = pileNul.Pop();
            Trait = -Trait;
        }

        // ---------- Partie ----------
        /// <summary>Joue un coup légal pour de bon : enregistre sa description et vérifie la fin de partie.</summary>
        public string Jouer(CoupEchecs c)
        {
            string desc = Decrire(c);
            string alg = Algebrique(c);
            Faire(c);
            Joues.Add(c);
            cles.Add(Cle());
            Fin = CalculerFin();
            if (Fin == FinPartie.Mat) { desc += ", échec et mat"; alg += "#"; }
            else if (EnEchec(Trait)) { desc += ", échec"; alg += "+"; }
            Descriptions.Add(desc);
            Notations.Add(alg);
            return desc;
        }

        public bool Annuler()
        {
            if (Joues.Count == 0) return false;
            Defaire();
            Joues.RemoveAt(Joues.Count - 1);
            Descriptions.RemoveAt(Descriptions.Count - 1);
            Notations.RemoveAt(Notations.Count - 1);
            cles.RemoveAt(cles.Count - 1);
            Fin = FinPartie.EnCours;
            return true;
        }

        FinPartie CalculerFin()
        {
            if (Legaux().Count == 0)
            {
                if (EnEchec(Trait)) { Gagnant = -Trait; return FinPartie.Mat; }
                Gagnant = 0; return FinPartie.Pat;
            }
            Gagnant = 0;
            if (Demi >= 100) return FinPartie.CinquanteCoups;
            ulong k = cles[cles.Count - 1];
            if (cles.Count(x => x == k) >= 3) return FinPartie.Repetition;
            if (MaterielInsuffisant()) return FinPartie.MaterielInsuffisant;
            return FinPartie.EnCours;
        }

        bool MaterielInsuffisant()
        {
            int mineurs = 0; var fous = new List<int>();
            for (int s = 0; s < 64; s++)
            {
                int t = Math.Abs(P[s]);
                if (t == Pion || t == Tour || t == Dame) return false;
                if (t == Cavalier) mineurs++;
                if (t == Fou) { mineurs++; fous.Add((s / 8 + s % 8) % 2); }
            }
            if (mineurs <= 1) return true;
            // seulement des fous, tous sur des cases de même couleur
            return mineurs == fous.Count && fous.Distinct().Count() == 1;
        }

        public CoupEchecs? Trouver(string uci)
        {
            foreach (var c in Legaux()) if (c.Uci() == uci) return c;
            return null;
        }

        // ---------- Textes ----------
        public static string NomPiece(int t)
        {
            switch (Math.Abs(t)) { case 1: return "pion"; case 2: return "cavalier"; case 3: return "fou"; case 4: return "tour"; case 5: return "dame"; case 6: return "roi"; }
            return "";
        }
        public static string NomPieceComplet(int p)
        {
            if (p == 0) return "vide";
            bool fem = Math.Abs(p) == Dame || Math.Abs(p) == Tour;
            return NomPiece(p) + (p > 0 ? (fem ? " blanche" : " blanc") : (fem ? " noire" : " noir"));
        }
        public static string Majuscule(string s) { return string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s.Substring(1); }

        public string Decrire(CoupEchecs c)
        {
            if (c.Drapeau == 2) return c.A % 8 == 6 ? "Petit roque" : "Grand roque";
            int p = P[c.De];
            string s = Majuscule(NomPiece(p)) + " " + NomCase(c.De);
            int prise = c.Drapeau == 1 ? Pion : P[c.A];
            if (prise != 0) s += " prend " + NomPiece(prise) + " " + NomCase(c.A) + (c.Drapeau == 1 ? " en passant" : "");
            else s += " en " + NomCase(c.A);
            if (c.Promo != 0) s += ", promu en " + NomPiece(c.Promo);
            return s;
        }

        /// <summary>Notation algébrique courte à la française : Cf3, exd5, O-O, e8=D+.</summary>
        public string Algebrique(CoupEchecs c)
        {
            if (c.Drapeau == 2) return c.A % 8 == 6 ? "O-O" : "O-O-O";
            int t = Math.Abs(P[c.De]);
            string lettres = " PCFTDR";
            var sb = new StringBuilder();
            bool prise = P[c.A] != 0 || c.Drapeau == 1;
            if (t == Pion) { if (prise) sb.Append((char)('a' + c.De % 8)); }
            else
            {
                sb.Append(lettres[t]);
                var autres = Legaux().Where(x => x.A == c.A && x.De != c.De && Math.Abs(P[x.De]) == t).ToList();
                if (autres.Count > 0)
                {
                    if (autres.All(x => x.De % 8 != c.De % 8)) sb.Append((char)('a' + c.De % 8));
                    else if (autres.All(x => x.De / 8 != c.De / 8)) sb.Append((char)('1' + c.De / 8));
                    else sb.Append(NomCase(c.De));
                }
            }
            if (prise) sb.Append('x');
            sb.Append(NomCase(c.A));
            if (c.Promo != 0) sb.Append('=').Append(lettres[c.Promo]);
            return sb.ToString();
        }

        /// <summary>Copie de la position seule, sans l'historique (pour l'ordinateur, qui réfléchit à part).</summary>
        public Echecs CopiePosition()
        {
            var e = new Echecs();
            Array.Copy(P, e.P, 64);
            e.Trait = Trait; e.Roques = Roques; e.EnPassant = EnPassant; e.Demi = Demi; e.NumeroCoup = NumeroCoup;
            e.PosRoi[0] = PosRoi[0]; e.PosRoi[1] = PosRoi[1];
            e.Joues.Clear(); e.cles.Clear(); e.Hash = e.Cle(); e.cles.Add(e.Hash);
            return e;
        }

        public long Perft(int prof)
        {
            if (prof == 0) return 1;
            long n = 0;
            foreach (var c in Legaux()) { Faire(c); if (Hash != Cle()) throw new Exception("clé fausse après " + c.Uci()); n += Perft(prof - 1); Defaire(); }
            return n;
        }
    }

    /// <summary>Joueur artificiel : recherche alpha-bêta avec approfondissement itératif et recherche de calme.</summary>
    public class IAEchecsSimple
    {
        static readonly int[] Valeur = { 0, 100, 320, 330, 500, 900, 0 };
        // Tables de position, vues du côté blanc, a1 = index 0
        static readonly int[] TPion = {
             0,  0,  0,  0,  0,  0,  0,  0,
             5, 10, 10,-20,-20, 10, 10,  5,
             5, -5,-10,  0,  0,-10, -5,  5,
             0,  0,  0, 20, 20,  0,  0,  0,
             5,  5, 10, 25, 25, 10,  5,  5,
            10, 10, 20, 30, 30, 20, 10, 10,
            50, 50, 50, 50, 50, 50, 50, 50,
             0,  0,  0,  0,  0,  0,  0,  0 };
        static readonly int[] TCav = {
            -50,-40,-30,-30,-30,-30,-40,-50,
            -40,-20,  0,  5,  5,  0,-20,-40,
            -30,  5, 10, 15, 15, 10,  5,-30,
            -30,  0, 15, 20, 20, 15,  0,-30,
            -30,  5, 15, 20, 20, 15,  5,-30,
            -30,  0, 10, 15, 15, 10,  0,-30,
            -40,-20,  0,  0,  0,  0,-20,-40,
            -50,-40,-30,-30,-30,-30,-40,-50 };
        static readonly int[] TFou = {
            -20,-10,-10,-10,-10,-10,-10,-20,
            -10,  5,  0,  0,  0,  0,  5,-10,
            -10, 10, 10, 10, 10, 10, 10,-10,
            -10,  0, 10, 10, 10, 10,  0,-10,
            -10,  5,  5, 10, 10,  5,  5,-10,
            -10,  0,  5, 10, 10,  5,  0,-10,
            -10,  0,  0,  0,  0,  0,  0,-10,
            -20,-10,-10,-10,-10,-10,-10,-20 };
        static readonly int[] TTour = {
              0,  0,  0,  5,  5,  0,  0,  0,
             -5,  0,  0,  0,  0,  0,  0, -5,
             -5,  0,  0,  0,  0,  0,  0, -5,
             -5,  0,  0,  0,  0,  0,  0, -5,
             -5,  0,  0,  0,  0,  0,  0, -5,
             -5,  0,  0,  0,  0,  0,  0, -5,
              5, 10, 10, 10, 10, 10, 10,  5,
              0,  0,  0,  0,  0,  0,  0,  0 };
        static readonly int[] TDame = {
            -20,-10,-10, -5, -5,-10,-10,-20,
            -10,  0,  5,  0,  0,  0,  0,-10,
            -10,  5,  5,  5,  5,  5,  0,-10,
              0,  0,  5,  5,  5,  5,  0, -5,
             -5,  0,  5,  5,  5,  5,  0, -5,
            -10,  0,  5,  5,  5,  5,  0,-10,
            -10,  0,  0,  0,  0,  0,  0,-10,
            -20,-10,-10, -5, -5,-10,-10,-20 };
        static readonly int[] TRoi = {
             20, 30, 10,  0,  0, 10, 30, 20,
             20, 20,  0,  0,  0,  0, 20, 20,
            -10,-20,-20,-20,-20,-20,-20,-10,
            -20,-30,-30,-40,-40,-30,-30,-20,
            -30,-40,-40,-50,-50,-40,-40,-30,
            -30,-40,-40,-50,-50,-40,-40,-30,
            -30,-40,-40,-50,-50,-40,-40,-30,
            -30,-40,-40,-50,-50,-40,-40,-30 };
        static readonly int[] TRoiFinale = {
            -50,-30,-30,-30,-30,-30,-30,-50,
            -30,-30,  0,  0,  0,  0,-30,-30,
            -30,-10, 20, 30, 30, 20,-10,-30,
            -30,-10, 30, 40, 40, 30,-10,-30,
            -30,-10, 30, 40, 40, 30,-10,-30,
            -30,-10, 20, 30, 30, 20,-10,-30,
            -30,-20,-10,  0,  0,-10,-20,-30,
            -50,-40,-30,-20,-20,-30,-40,-50 };

        const int Mat = 100000;
        readonly Random rnd = new Random();
        Echecs e;
        Stopwatch chrono;
        long limite;
        bool stop;
        long noeuds;
        readonly CoupEchecs[,] tueurs = new CoupEchecs[64, 2];

        public static int Evaluer(Echecs e)
        {
            int score = 0, matNonPion = 0;
            for (int s = 0; s < 64; s++) { int t = Math.Abs(e.P[s]); if (t >= 2 && t <= 5) matNonPion += Valeur[t]; }
            bool finale = matNonPion <= 1300;
            int fousB = 0, fousN = 0;
            for (int s = 0; s < 64; s++)
            {
                int p = e.P[s];
                if (p == 0) continue;
                int t = Math.Abs(p);
                int idx = p > 0 ? s : (7 - s / 8) * 8 + s % 8;
                int v = Valeur[t];
                switch (t)
                {
                    case 1: v += TPion[idx]; break;
                    case 2: v += TCav[idx]; break;
                    case 3: v += TFou[idx]; if (p > 0) fousB++; else fousN++; break;
                    case 4: v += TTour[idx]; break;
                    case 5: v += TDame[idx]; break;
                    case 6: v += finale ? TRoiFinale[idx] : TRoi[idx]; break;
                }
                score += p > 0 ? v : -v;
            }
            if (fousB >= 2) score += 30;
            if (fousN >= 2) score -= 30;
            return score * e.Trait;
        }

        /// <summary>Choisit un coup. niveau : 1 débutant, 2 moyen, 3 expert.</summary>
        public CoupEchecs Choisir(Echecs partie, int niveau, int tempsMax = 0)
        {
            e = partie.CopiePosition();   // copie de travail, pour ne pas toucher à la partie affichée

            var coups = e.Legaux();
            if (coups.Count == 1) return coups[0];

            if (niveau == 1)
            {
                // Débutant : regarde un coup et demi plus loin, se trompe souvent
                var notes = new List<KeyValuePair<CoupEchecs, int>>();
                chrono = Stopwatch.StartNew(); limite = 10000; stop = false;
                foreach (var c in coups)
                {
                    e.Faire(c);
                    int v = -Recherche(1, -Mat, Mat, 1);
                    e.Defaire();
                    notes.Add(new KeyValuePair<CoupEchecs, int>(c, v + rnd.Next(-150, 151)));
                }
                return notes.OrderByDescending(x => x.Value).First().Key;
            }

            limite = tempsMax > 0 ? tempsMax : niveau == 2 ? 1200 : 4000;
            int profMax = niveau == 2 ? 4 : 30;
            chrono = Stopwatch.StartNew();
            stop = false; noeuds = 0;
            Array.Clear(tueurs, 0, tueurs.Length);
            CoupEchecs meilleur = coups[0];
            var ordre = coups.ToList();
            for (int prof = 1; prof <= profMax; prof++)
            {
                int alpha = -Mat - 1;
                CoupEchecs meilleurIci = ordre[0];
                var sc = new List<KeyValuePair<CoupEchecs, int>>();
                foreach (var c in ordre)
                {
                    e.Faire(c);
                    int borne = niveau == 2 ? alpha - 25 : alpha;
                    int v = -Recherche(prof - 1, -Mat - 1, -borne, 1);
                    e.Defaire();
                    if (stop) break;
                    sc.Add(new KeyValuePair<CoupEchecs, int>(c, v));
                    if (v > alpha) { alpha = v; meilleurIci = c; }
                }
                if (stop && sc.Count == 0) break;
                meilleur = meilleurIci;
                // au niveau moyen, un peu de variété entre coups presque équivalents
                if (niveau == 2 && sc.Count == ordre.Count)
                {
                    var proches = sc.Where(x => x.Value > alpha - 25).Select(x => x.Key).ToList();
                    meilleur = proches[rnd.Next(proches.Count)];
                }
                if (stop) break;
                ordre = sc.OrderByDescending(x => x.Value).Select(x => x.Key).Concat(ordre.Skip(sc.Count)).ToList();
                if (Math.Abs(alpha) > Mat - 100) break;          // mat trouvé
                if (chrono.ElapsedMilliseconds > limite / 2) break;
            }
            // variété dans l'ouverture pour l'expert aussi
            return meilleur;
        }

        int Recherche(int prof, int alpha, int beta, int ply)
        {
            if ((++noeuds & 2047) == 0 && chrono.ElapsedMilliseconds > limite) stop = true;
            if (stop) return 0;
            if (e.Demi >= 100) return 0;
            bool echec = e.EnEchec(e.Trait);
            if (echec) prof++;
            if (prof <= 0) return Calme(alpha, beta, ply, 0);

            var ps = new List<CoupEchecs>(48);
            e.Pseudo(ps);
            Ordonner(ps, ply);
            int legaux = 0, co = e.Trait;
            foreach (var c in ps)
            {
                e.Faire(c);
                if (e.EnEchec(co)) { e.Defaire(); continue; }
                legaux++;
                int v = -Recherche(prof - 1, -beta, -alpha, ply + 1);
                e.Defaire();
                if (stop) return 0;
                if (v >= beta)
                {
                    if (e.P[c.A] == 0 && ply < 64) { tueurs[ply, 1] = tueurs[ply, 0]; tueurs[ply, 0] = c; }
                    return beta;
                }
                if (v > alpha) alpha = v;
            }
            if (legaux == 0) return echec ? -Mat + ply : 0;
            return alpha;
        }

        int Calme(int alpha, int beta, int ply, int qprof)
        {
            if ((++noeuds & 2047) == 0 && chrono.ElapsedMilliseconds > limite) stop = true;
            if (stop) return 0;
            int stand = Evaluer(e);
            if (stand >= beta) return beta;
            if (stand > alpha) alpha = stand;
            if (qprof > 8) return alpha;
            var ps = new List<CoupEchecs>(16);
            e.Pseudo(ps, true);
            Ordonner(ps, -1);
            int co = e.Trait;
            foreach (var c in ps)
            {
                e.Faire(c);
                if (e.EnEchec(co)) { e.Defaire(); continue; }
                int v = -Calme(-beta, -alpha, ply + 1, qprof + 1);
                e.Defaire();
                if (stop) return 0;
                if (v >= beta) return beta;
                if (v > alpha) alpha = v;
            }
            return alpha;
        }

        void Ordonner(List<CoupEchecs> ps, int ply)
        {
            var notes = new int[ps.Count];
            for (int i = 0; i < ps.Count; i++)
            {
                var c = ps[i];
                int victime = c.Drapeau == 1 ? 1 : Math.Abs(e.P[c.A]);
                int n = 0;
                if (victime != 0) n = 10000 + Valeur[victime] * 10 - Valeur[Math.Abs(e.P[c.De])] / 10;
                if (c.Promo == Echecs.Dame) n += 9000;
                if (ply >= 0 && ply < 64 && victime == 0)
                {
                    if (tueurs[ply, 0].Egal(c) && (c.De != c.A)) n += 5000;
                    else if (tueurs[ply, 1].Egal(c) && (c.De != c.A)) n += 4000;
                }
                notes[i] = n;
            }
            var arr = ps.ToArray();
            Array.Sort(notes, arr);
            ps.Clear();
            for (int i = arr.Length - 1; i >= 0; i--) ps.Add(arr[i]);
        }
    }
}
