using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace EchecsDames
{
    /// <summary>
    /// Joueur artificiel des échecs.
    /// Niveaux débutant et moyen : moteur simple (IAEchecsSimple).
    /// Niveau expert : recherche PVS avec table de transposition, coup nul, réductions des coups tardifs,
    /// coups « tueurs » et historique, évaluation progressive milieu de jeu / finale, petit livre d'ouvertures.
    /// </summary>
    public class IAEchecs
    {
        const int Mat = 30000, Infini = 32000, MaxPly = 100;
        static readonly int[] ValMg = { 0, 82, 337, 365, 477, 1025, 0 };
        static readonly int[] ValEg = { 0, 94, 281, 297, 512, 936, 0 };
        static readonly int[] Phase = { 0, 0, 1, 1, 2, 4, 0 };
        static readonly int[] ValTri = { 0, 100, 320, 330, 500, 900, 2000 };

        readonly Random rnd = new Random();
        Echecs e;
        Stopwatch chrono;
        long limite, noeuds;
        bool stop;

        // Table de transposition
        const int TailleTT = 1 << 21;
        static ulong[] ttCle = new ulong[TailleTT];
        static int[] ttCoup = new int[TailleTT];
        static short[] ttScore = new short[TailleTT];
        static sbyte[] ttProf = new sbyte[TailleTT];
        static byte[] ttType = new byte[TailleTT];      // 1 exact, 2 borne basse, 3 borne haute
        static readonly object verrou = new object();

        readonly int[,] tueurs = new int[MaxPly + 2, 2];
        readonly int[,] historique = new int[13, 64];
        readonly ulong[] pileCles = new ulong[1024];
        int nbCles;
        readonly List<CoupEchecs>[] tampons = Enumerable.Range(0, MaxPly + 2).Select(i => new List<CoupEchecs>(64)).ToArray();
        readonly int[][] notesTampon = Enumerable.Range(0, MaxPly + 2).Select(i => new int[256]).ToArray();

        static int Code(CoupEchecs c) { return c.De | (c.A << 6) | (c.Promo << 12) | (c.Drapeau << 15) | (1 << 20); }

        public CoupEchecs Choisir(Echecs partie, int niveau, int tempsMax = 0)
        {
            if (niveau < 3) return new IAEchecsSimple().Choisir(partie, niveau, tempsMax);
            // expert : limité en nombre de positions examinées (environ 2000 Elo, quel que soit l'ordinateur)
            // maître : toute la force, 4 secondes par coup
            lock (verrou) return ChoisirExpert(partie, tempsMax > 0 ? tempsMax : 4000, niveau == 3 ? 15000 : 0);
        }

        long noeudsMax;

        CoupEchecs ChoisirExpert(Echecs partie, int temps, long maxNoeuds)
        {
            e = partie.CopiePosition();
            var coups = e.Legaux();
            if (coups.Count == 1) return coups[0];

            var livre = Livre.Proposer(partie.Joues.Select(c => c.Uci()).ToList(), rnd);
            if (livre != null) foreach (var c in coups) if (c.Uci() == livre) return c;

            nbCles = 0;
            foreach (var k in partie.HistoriqueCles) if (nbCles < 900) pileCles[nbCles++] = k;
            nbCles--;     // la position actuelle sera ré-empilée par la recherche
            if (nbCles < 0) nbCles = 0;

            chrono = Stopwatch.StartNew();
            limite = temps; stop = false; noeuds = 0; noeudsMax = maxNoeuds;
            Array.Clear(tueurs, 0, tueurs.Length);
            for (int p = 0; p < 13; p++) for (int s = 0; s < 64; s++) historique[p, s] /= 8;

            // ordre de départ : le coup de la table s'il y en a un, puis les prises
            CoupEchecs meilleur = coups[0];
            int scorePrec = 0;
            for (int prof = 1; prof <= 64; prof++)
            {
                int a = -Infini, b = Infini;
                if (prof >= 5) { a = scorePrec - 35; b = scorePrec + 35; }
                int v;
                while (true)
                {
                    v = Racine(prof, a, b, coups);
                    if (stop) break;
                    if (v <= a) { a = Math.Max(-Infini, a - 150); if (a < -Infini + 400) a = -Infini; continue; }
                    if (v >= b) { b = Math.Min(Infini, b + 150); if (b > Infini - 400) b = Infini; continue; }
                    break;
                }
                if (racineMeilleur.HasValue && (!stop || racineComplete)) meilleur = racineMeilleur.Value;
                if (stop) break;
                scorePrec = v;
                if (journal) Console.Error.WriteLine("prof " + prof + " score " + v + " coup " + meilleur.Uci() + " noeuds " + noeuds + " ms " + chrono.ElapsedMilliseconds);
                if (Math.Abs(v) > Mat - 200 && prof > 6) break;
                if (chrono.ElapsedMilliseconds > limite * 45 / 100) break;
                if (noeudsMax > 0 && noeuds > noeudsMax * 45 / 100) break;
            }
            return meilleur;
        }

        static readonly bool journal = Environment.GetEnvironmentVariable("ECHECSDAMES_IA") != null;
        CoupEchecs? racineMeilleur;
        bool racineComplete;

        int Racine(int prof, int alpha, int beta, List<CoupEchecs> coups)
        {
            racineMeilleur = null; racineComplete = false;
            int ttm = SondeCoup(e.Hash);
            // trier : coup de la table d'abord, puis par score de tri
            var notes = coups.Select(c => Code(c) == ttm ? 1 << 28 : NoteCoup(c, 0, 0)).ToArray();
            var tab = coups.ToArray();
            Array.Sort(notes, tab);
            Array.Reverse(tab);
            coups.Clear(); coups.AddRange(tab);

            int meilleurScore = -Infini, n = 0;
            pileCles[nbCles] = e.Hash;
            foreach (var c in coups)
            {
                e.Faire(c);
                nbCles++;
                int v;
                if (n == 0) v = -Recherche(prof - 1, -beta, -alpha, 1, true);
                else
                {
                    v = -Recherche(prof - 1, -alpha - 1, -alpha, 1, true);
                    if (v > alpha && v < beta && !stop) v = -Recherche(prof - 1, -beta, -alpha, 1, true);
                }
                nbCles--;
                e.Defaire();
                n++;
                if (stop) return meilleurScore;
                if (v > meilleurScore)
                {
                    meilleurScore = v;
                    racineMeilleur = c;
                    if (v > alpha) alpha = v;
                    if (v >= beta) break;
                }
            }
            racineComplete = true;
            if (racineMeilleur.HasValue) Stocker(e.Hash, prof, meilleurScore, meilleurScore >= beta ? 2 : 1, Code(racineMeilleur.Value), 0);
            return meilleurScore;
        }

        bool Repetition()
        {
            ulong k = e.Hash;
            int min = Math.Max(0, nbCles - e.Demi);
            for (int i = nbCles - 2; i >= min; i -= 2) if (pileCles[i] == k) return true;
            return false;
        }

        int Recherche(int prof, int alpha, int beta, int ply, bool nulPermis)
        {
            if ((++noeuds & 2047) == 0 && (chrono.ElapsedMilliseconds > limite || (noeudsMax > 0 && noeuds > noeudsMax))) stop = true;
            if (stop) return 0;
            if (e.Demi >= 100 || Repetition() || ply >= MaxPly) return 0;
            pileCles[nbCles] = e.Hash;

            // élagage par distance au mat
            alpha = Math.Max(alpha, -Mat + ply);
            beta = Math.Min(beta, Mat - ply - 1);
            if (alpha >= beta) return alpha;

            bool pv = beta - alpha > 1;
            int co = e.Trait;
            bool echec = e.EnEchec(co);
            if (echec) prof++;
            if (prof <= 0) return Calme(alpha, beta, ply, 0);

            int ttCoupCode = 0;
            int idx = (int)(e.Hash & (TailleTT - 1));
            if (ttCle[idx] == e.Hash)
            {
                ttCoupCode = ttCoup[idx];
                if (!pv && ttProf[idx] >= prof)
                {
                    int s = DeTable(ttScore[idx], ply);
                    int t = ttType[idx];
                    if (t == 1 || (t == 2 && s >= beta) || (t == 3 && s <= alpha)) return s;
                }
            }

            int statique = echec ? -Infini : Evaluer(e);

            if (!pv && !echec)
            {
                // élagage inverse : la position est déjà bien au-dessus de beta
                if (prof <= 4 && statique - 90 * prof >= beta && Math.Abs(beta) < Mat - 200) return statique - 90 * prof;
                // coup nul
                if (nulPermis && prof >= 3 && statique >= beta && PiecesHorsPions(co))
                {
                    int r = 2 + prof / 4 + Math.Min(2, (statique - beta) / 200);
                    e.FaireNul(); nbCles++;
                    int v = -Recherche(prof - 1 - r, -beta, -beta + 1, ply + 1, false);
                    nbCles--; e.DefaireNul();
                    if (stop) return 0;
                    if (v >= beta) return v >= Mat - 200 ? beta : v;
                }
            }

            var liste = tampons[ply];
            liste.Clear();
            e.Pseudo(liste);
            var notes = notesTampon[ply];
            int nb = Math.Min(liste.Count, 256);
            for (int i = 0; i < nb; i++) notes[i] = Code(liste[i]) == ttCoupCode ? 1 << 28 : NoteCoup(liste[i], ply, 1);

            int meilleur = -Infini, meilleurCode = 0, legaux = 0, alphaDepart = alpha;
            for (int i = 0; i < nb; i++)
            {
                // sélection du meilleur coup restant
                int bi = i;
                for (int j = i + 1; j < nb; j++) if (notes[j] > notes[bi]) bi = j;
                if (bi != i) { var tc = liste[i]; liste[i] = liste[bi]; liste[bi] = tc; int tn = notes[i]; notes[i] = notes[bi]; notes[bi] = tn; }
                var c = liste[i];
                bool prise = e.P[c.A] != 0 || c.Drapeau == 1;
                bool calme = !prise && c.Promo == 0;
                int piece = e.P[c.De];

                e.Faire(c);
                if (e.EnEchec(co)) { e.Defaire(); continue; }
                legaux++;
                bool donneEchec = e.EnEchec(-co);

                // élagage de futilité : coups calmes sans espoir près des feuilles
                if (!pv && !echec && calme && !donneEchec && legaux > 1 && prof <= 2 && statique + 120 + 110 * prof <= alpha)
                {
                    e.Defaire();
                    continue;
                }
                // élagage des coups tardifs à faible profondeur
                if (!pv && !echec && calme && !donneEchec && prof <= 3 && legaux > 4 + prof * prof * 2 && meilleur > -Mat + 200)
                {
                    e.Defaire();
                    continue;
                }

                nbCles++;
                int v;
                if (legaux == 1) v = -Recherche(prof - 1, -beta, -alpha, ply + 1, true);
                else
                {
                    int red = 0;
                    if (prof >= 3 && calme && !echec && !donneEchec && legaux > 3)
                    {
                        red = 1 + (legaux > 8 ? 1 : 0) + (prof > 7 ? 1 : 0);
                        if (pv) red--;
                        if (notes[i] >= 80000) red = Math.Max(0, red - 1);   // coups tueurs
                        if (red > prof - 2) red = prof - 2;
                        if (red < 0) red = 0;
                    }
                    v = -Recherche(prof - 1 - red, -alpha - 1, -alpha, ply + 1, true);
                    if (v > alpha && red > 0 && !stop) v = -Recherche(prof - 1, -alpha - 1, -alpha, ply + 1, true);
                    if (v > alpha && v < beta && !stop) v = -Recherche(prof - 1, -beta, -alpha, ply + 1, true);
                }
                nbCles--;
                e.Defaire();
                if (stop) return 0;

                if (v > meilleur)
                {
                    meilleur = v;
                    meilleurCode = Code(c);
                    if (v > alpha)
                    {
                        alpha = v;
                        if (v >= beta)
                        {
                            if (calme)
                            {
                                if (tueurs[ply, 0] != meilleurCode) { tueurs[ply, 1] = tueurs[ply, 0]; tueurs[ply, 0] = meilleurCode; }
                                historique[piece + 6, c.A] += prof * prof;
                                if (historique[piece + 6, c.A] > 1000000) for (int p = 0; p < 13; p++) for (int s = 0; s < 64; s++) historique[p, s] /= 2;
                            }
                            break;
                        }
                    }
                }
            }
            if (legaux == 0) return echec ? -Mat + ply : 0;
            Stocker(e.Hash, prof, meilleur, meilleur >= beta ? 2 : meilleur > alphaDepart ? 1 : 3, meilleurCode, ply);
            return meilleur;
        }

        int Calme(int alpha, int beta, int ply, int qprof)
        {
            if ((++noeuds & 2047) == 0 && (chrono.ElapsedMilliseconds > limite || (noeudsMax > 0 && noeuds > noeudsMax))) stop = true;
            if (stop) return 0;
            int stand = Evaluer(e);
            if (stand >= beta) return stand;
            if (stand > alpha) alpha = stand;
            if (ply >= MaxPly) return stand;
            var liste = tampons[ply];
            liste.Clear();
            e.Pseudo(liste, true);
            var notes = notesTampon[ply];
            int nb = Math.Min(liste.Count, 256);
            for (int i = 0; i < nb; i++) notes[i] = NoteCoup(liste[i], ply, 0);
            int co = e.Trait;
            int meilleur = stand;
            for (int i = 0; i < nb; i++)
            {
                int bi = i;
                for (int j = i + 1; j < nb; j++) if (notes[j] > notes[bi]) bi = j;
                if (bi != i) { var tc = liste[i]; liste[i] = liste[bi]; liste[bi] = tc; int tn = notes[i]; notes[i] = notes[bi]; notes[bi] = tn; }
                var c = liste[i];
                int victime = c.Drapeau == 1 ? 1 : Math.Abs(e.P[c.A]);
                int attaquant = Math.Abs(e.P[c.De]);
                // élagage delta : même en gagnant la pièce, on reste sous alpha
                if (c.Promo == 0 && stand + ValTri[victime] + 200 < alpha) continue;
                // mauvaise prise : pièce plus chère prenant une pièce défendue
                if (c.Promo == 0 && ValTri[attaquant] > ValTri[victime] + 50 && e.Attaquee(c.A, -co)) continue;
                e.Faire(c);
                if (e.EnEchec(co)) { e.Defaire(); continue; }
                int v = -Calme(-beta, -alpha, ply + 1, qprof + 1);
                e.Defaire();
                if (stop) return 0;
                if (v > meilleur)
                {
                    meilleur = v;
                    if (v > alpha) { alpha = v; if (v >= beta) break; }
                }
            }
            return meilleur;
        }

        int NoteCoup(CoupEchecs c, int ply, int avecCalmes)
        {
            int victime = c.Drapeau == 1 ? 1 : Math.Abs(e.P[c.A]);
            int attaquant = Math.Abs(e.P[c.De]);
            if (victime != 0 || c.Promo == Echecs.Dame)
            {
                int n = 1000000 + ValTri[victime] * 16 - ValTri[attaquant] / 8;
                if (c.Promo == Echecs.Dame) n += 800 * 16;
                // les prises perdantes passent après les coups tueurs
                if (victime != 0 && ValTri[attaquant] > ValTri[victime] + 50 && e.Attaquee(c.A, -e.Trait)) n -= 1000000 + 100000;
                return n;
            }
            if (c.Promo != 0) return -50000;
            if (avecCalmes == 0) return 0;
            int code = Code(c);
            if (tueurs[ply, 0] == code) return 90000;
            if (tueurs[ply, 1] == code) return 80000;
            return Math.Min(70000, historique[e.P[c.De] + 6, c.A]);
        }

        bool PiecesHorsPions(int co)
        {
            for (int s = 0; s < 64; s++) { int p = e.P[s] * co; if (p >= 2 && p <= 5) return true; }
            return false;
        }

        // ---------- Table de transposition ----------
        static int VersTable(int s, int ply) { return s > Mat - 200 ? s + ply : s < -Mat + 200 ? s - ply : s; }
        static int DeTable(int s, int ply) { return s > Mat - 200 ? s - ply : s < -Mat + 200 ? s + ply : s; }

        static void Stocker(ulong cle, int prof, int score, int type, int coup, int ply)
        {
            int i = (int)(cle & (TailleTT - 1));
            if (ttCle[i] == cle && ttProf[i] > prof && type != 1) return;
            ttCle[i] = cle; ttProf[i] = (sbyte)Math.Min(127, prof); ttScore[i] = (short)VersTable(score, ply); ttType[i] = (byte)type;
            if (coup != 0 || ttCle[i] != cle) ttCoup[i] = coup;
        }

        static int SondeCoup(ulong cle)
        {
            int i = (int)(cle & (TailleTT - 1));
            return ttCle[i] == cle ? ttCoup[i] : 0;
        }

        // ---------- Évaluation ----------
        // Tables de position (vues des blancs, a1 = index 0), milieu de jeu puis finale.
        static readonly int[] PionMg = {
              0,  0,  0,  0,  0,  0,  0,  0,
             -5,  0,  0,-20,-20, 10, 10, -5,
             -5, -5,  0,  5,  5,-10, -5, -5,
              0,  0, 10, 25, 25,  5,  0, -5,
              5,  5, 15, 30, 30, 15,  5,  5,
             20, 25, 35, 45, 45, 35, 25, 20,
             80, 80, 80, 80, 80, 80, 80, 80,
              0,  0,  0,  0,  0,  0,  0,  0 };
        static readonly int[] PionEg = {
              0,  0,  0,  0,  0,  0,  0,  0,
             10, 10, 10, 10, 10, 10, 10, 10,
              5,  5,  5,  5,  5,  5,  5,  5,
             10, 10, 10, 10, 10, 10, 10, 10,
             25, 25, 25, 25, 25, 25, 25, 25,
             55, 55, 55, 55, 55, 55, 55, 55,
            120,120,120,120,120,120,120,120,
              0,  0,  0,  0,  0,  0,  0,  0 };
        static readonly int[] Cav = {
            -60,-25,-30,-20,-20,-30,-25,-60,
            -30,-20,  0,  5,  5,  0,-20,-30,
            -25,  5, 15, 15, 15, 15,  5,-25,
            -15,  5, 15, 20, 20, 15,  5,-15,
            -10, 10, 20, 25, 25, 20, 10,-10,
            -15, 10, 20, 25, 25, 20, 10,-15,
            -30,-15,  5, 10, 10,  5,-15,-30,
            -60,-40,-30,-25,-25,-30,-40,-60 };
        static readonly int[] Fou = {
            -20,-10,-15,-10,-10,-15,-10,-20,
              0, 15,  5,  5,  5,  5, 15,  0,
             -5, 10, 10, 10, 10, 10, 10, -5,
             -5,  5, 15, 15, 15, 15,  5, -5,
             -5, 10, 10, 15, 15, 10, 10, -5,
             -5,  5, 10, 10, 10, 10,  5, -5,
            -10,  0,  0,  0,  0,  0,  0,-10,
            -20,-10,-10,-10,-10,-10,-10,-20 };
        static readonly int[] TourMg = {
             -5,  0,  5, 10, 10,  5,  0, -5,
            -15, -5,  0,  0,  0,  0, -5,-15,
            -15, -5,  0,  0,  0,  0, -5,-15,
            -10, -5,  0,  0,  0,  0, -5,-10,
             -5,  0,  0,  5,  5,  0,  0, -5,
              0,  5,  5,  5,  5,  5,  5,  0,
             20, 25, 25, 25, 25, 25, 25, 20,
             10, 10, 10, 10, 10, 10, 10, 10 };
        static readonly int[] DameMg = {
            -15,-10, -5,  5, -5,-10,-10,-20,
            -10,  0,  5,  5,  5,  0,  0,-10,
            -10,  0,  5,  5,  5,  5,  0,-10,
             -5,  0,  5,  5,  5,  5,  0, -5,
             -5,  0,  5,  5,  5,  5,  0, -5,
            -10,  0,  5,  5,  5,  5,  0,-10,
            -10, -5,  0,  0,  0,  0, -5,-10,
            -20,-10,-10, -5, -5,-10,-10,-20 };
        static readonly int[] RoiMg = {
             20, 35, 10,-15,  0,-10, 35, 25,
             10, 10,-10,-25,-25,-15, 10, 15,
            -15,-25,-30,-40,-40,-30,-25,-15,
            -30,-40,-45,-55,-55,-45,-40,-30,
            -40,-50,-55,-65,-65,-55,-50,-40,
            -50,-60,-60,-70,-70,-60,-60,-50,
            -50,-60,-60,-70,-70,-60,-60,-50,
            -50,-60,-60,-70,-70,-60,-60,-50 };
        static readonly int[] RoiEg = {
            -50,-35,-25,-20,-20,-25,-35,-50,
            -30,-15,  0,  5,  5,  0,-15,-30,
            -25,  0, 15, 25, 25, 15,  0,-25,
            -20,  5, 25, 35, 35, 25,  5,-20,
            -15, 10, 30, 40, 40, 30, 10,-15,
            -15, 10, 25, 35, 35, 25, 10,-15,
            -25,  0, 10, 15, 15, 10,  0,-25,
            -50,-30,-20,-15,-15,-20,-30,-50 };
        static readonly int[] PasseMg = { 0, 0, 5, 10, 20, 35, 60, 0 };
        static readonly int[] PasseEg = { 0, 5, 15, 30, 50, 85, 130, 0 };
        static readonly int[] DL = { 1, -1, 0, 0, 1, 1, -1, -1 }, DC = { 0, 0, 1, -1, 1, -1, 1, -1 };
        static readonly int[] KL = { 1, 2, 2, 1, -1, -2, -2, -1 }, KC = { 2, 1, -1, -2, -2, -1, 1, 2 };

        public static int Evaluer(Echecs e)
        {
            var P = e.P;
            int mg = 0, eg = 0, phase = 0;
            int[] pionsB = new int[8], pionsN = new int[8];
            int fousB = 0, fousN = 0;
            for (int s = 0; s < 64; s++)
            {
                if (P[s] == 1) pionsB[s % 8]++;
                else if (P[s] == -1) pionsN[s % 8]++;
            }
            for (int s = 0; s < 64; s++)
            {
                int p = P[s];
                if (p == 0) continue;
                int t = p > 0 ? p : -p;
                int sg = p > 0 ? 1 : -1;
                int idx = p > 0 ? s : (7 - s / 8) * 8 + s % 8;     // case vue de son propre camp
                int rangRel = idx / 8, col = s % 8;
                phase += Phase[t];
                int m = ValMg[t], f = ValEg[t];
                switch (t)
                {
                    case 1:
                        {
                            m += PionMg[idx]; f += PionEg[idx];
                            int[] miens = p > 0 ? pionsB : pionsN, siens = p > 0 ? pionsN : pionsB;
                            if (miens[col] > 1) { m -= 8; f -= 18; }
                            bool isole = (col == 0 || miens[col - 1] == 0) && (col == 7 || miens[col + 1] == 0);
                            if (isole) { m -= 12; f -= 14; }
                            if (Passe(P, s, sg)) { m += PasseMg[rangRel]; f += PasseEg[rangRel]; }
                            break;
                        }
                    case 2:
                        {
                            m += Cav[idx]; f += Cav[idx] / 2;
                            int mob = 0, l = s / 8;
                            for (int k = 0; k < 8; k++)
                            {
                                int nl = l + KL[k], nc = col + KC[k];
                                if (nl < 0 || nl > 7 || nc < 0 || nc > 7) continue;
                                int x = P[nl * 8 + nc];
                                if (x * sg > 0) continue;
                                // case attaquée par un pion adverse : peu utile
                                int lp = nl + sg;
                                bool parPion = lp >= 0 && lp <= 7 && ((nc > 0 && P[lp * 8 + nc - 1] == -sg) || (nc < 7 && P[lp * 8 + nc + 1] == -sg));
                                if (!parPion) mob++;
                            }
                            m += (mob - 4) * 4; f += (mob - 4) * 4;
                            break;
                        }
                    case 3:
                        {
                            if (p > 0) fousB++; else fousN++;
                            m += Fou[idx]; f += Fou[idx] / 2;
                            int mob = Mobilite(P, s, sg, 4, 8);
                            m += (mob - 6) * 5; f += (mob - 6) * 5;
                            break;
                        }
                    case 4:
                        {
                            m += TourMg[idx];
                            int mob = Mobilite(P, s, sg, 0, 4);
                            m += (mob - 7) * 2; f += (mob - 7) * 4;
                            int[] miens = p > 0 ? pionsB : pionsN, siens = p > 0 ? pionsN : pionsB;
                            if (miens[col] == 0) { if (siens[col] == 0) { m += 25; f += 10; } else { m += 12; f += 5; } }
                            break;
                        }
                    case 5:
                        {
                            m += DameMg[idx]; f += DameMg[idx] / 2;
                            int mob = Mobilite(P, s, sg, 0, 8);
                            m += (mob - 13) * 1; f += (mob - 13) * 2;
                            break;
                        }
                    case 6:
                        {
                            m += RoiMg[idx]; f += RoiEg[idx];
                            m += Bouclier(P, s, sg);
                            break;
                        }
                }
                mg += sg * m; eg += sg * f;
            }
            if (fousB >= 2) { mg += 30; eg += 50; }
            if (fousN >= 2) { mg -= 30; eg -= 50; }
            if (phase > 24) phase = 24;
            int score = (mg * phase + eg * (24 - phase)) / 24;
            // finale sans pion pour le camp qui mène et peu de matériel : tendre vers la nulle
            score = AjusterNulle(P, score);
            return score * e.Trait + 10;
        }

        static int AjusterNulle(int[] P, int score)
        {
            int fort = score > 0 ? 1 : -1;
            int pions = 0, mat = 0;
            for (int s = 0; s < 64; s++)
            {
                int p = P[s] * fort;
                if (p == 1) pions++;
                else if (p >= 2 && p <= 5) mat += ValTri[p];
            }
            if (pions == 0 && mat <= 330) return score / 8;     // un seul cavalier ou fou : ne peut pas gagner
            return score;
        }

        static bool Passe(int[] P, int s, int sg)
        {
            int l = s / 8, c = s % 8;
            for (int nl = l + sg; nl >= 0 && nl <= 7; nl += sg)
                for (int dc = -1; dc <= 1; dc++)
                {
                    int nc = c + dc;
                    if (nc < 0 || nc > 7) continue;
                    if (P[nl * 8 + nc] == -sg) return false;
                }
            return true;
        }

        static int Mobilite(int[] P, int s, int sg, int d0, int d1)
        {
            int n = 0, l = s / 8, c = s % 8;
            for (int d = d0; d < d1; d++)
            {
                int nl = l + DL[d], nc = c + DC[d];
                while (nl >= 0 && nl <= 7 && nc >= 0 && nc <= 7)
                {
                    int x = P[nl * 8 + nc];
                    if (x * sg > 0) break;
                    n++;
                    if (x != 0) break;
                    nl += DL[d]; nc += DC[d];
                }
            }
            return n;
        }

        static int Bouclier(int[] P, int s, int sg)
        {
            int l = s / 8, c = s % 8;
            int rangRel = sg > 0 ? l : 7 - l;
            if (rangRel > 1) return -20;
            int bonus = 0;
            for (int dc = -1; dc <= 1; dc++)
            {
                int nc = c + dc;
                if (nc < 0 || nc > 7) continue;
                int l1 = l + sg, l2 = l + 2 * sg;
                if (l1 >= 0 && l1 <= 7 && P[l1 * 8 + nc] == sg) bonus += 12;
                else if (l2 >= 0 && l2 <= 7 && P[l2 * 8 + nc] == sg) bonus += 5;
                else bonus -= 12;
            }
            return bonus;
        }
    }

    /// <summary>Petit livre d'ouvertures : des débuts de partie classiques, pour varier et gagner du temps.</summary>
    static class Livre
    {
        static readonly string[] Lignes = {
            "e2e4 e7e5 g1f3 b8c6 f1b5 a7a6 b5a4 g8f6 e1g1 f8e7 f1e1 b7b5 a4b3 d7d6 c2c3 e8g8",
            "e2e4 e7e5 g1f3 b8c6 f1b5 g8f6 e1g1 f6e4 d2d4 e4d6 b5c6 d7c6 d4e5 d6f5",
            "e2e4 e7e5 g1f3 b8c6 f1c4 f8c5 c2c3 g8f6 d2d3 d7d6 e1g1 e8g8",
            "e2e4 e7e5 g1f3 b8c6 f1c4 g8f6 d2d3 f8e7 e1g1 e8g8",
            "e2e4 e7e5 g1f3 b8c6 d2d4 e5d4 f3d4 g8f6 d4c6 b7c6 e4e5 d8e7",
            "e2e4 e7e5 g1f3 g8f6 f3e5 d7d6 e5f3 f6e4 d2d4 d6d5 f1d3",
            "e2e4 c7c5 g1f3 d7d6 d2d4 c5d4 f3d4 g8f6 b1c3 a7a6 c1e3 e7e5 d4b3",
            "e2e4 c7c5 g1f3 d7d6 d2d4 c5d4 f3d4 g8f6 b1c3 g7g6 c1e3 f8g7 f2f3 e8g8",
            "e2e4 c7c5 g1f3 b8c6 d2d4 c5d4 f3d4 g8f6 b1c3 e7e5 d4b5 d7d6",
            "e2e4 c7c5 g1f3 e7e6 d2d4 c5d4 f3d4 a7a6 f1d3 g8f6 e1g1",
            "e2e4 c7c5 b1c3 b8c6 g2g3 g7g6 f1g2 f8g7 d2d3 d7d6",
            "e2e4 e7e6 d2d4 d7d5 b1c3 g8f6 c1g5 f8e7 e4e5 f6d7 g5e7 d8e7",
            "e2e4 e7e6 d2d4 d7d5 b1d2 c7c5 e4d5 e6d5 g1f3 b8c6",
            "e2e4 e7e6 d2d4 d7d5 e4e5 c7c5 c2c3 b8c6 g1f3 d8b6",
            "e2e4 c7c6 d2d4 d7d5 b1c3 d5e4 c3e4 c8f5 e4g3 f5g6 h2h4 h7h6",
            "e2e4 c7c6 d2d4 d7d5 e4e5 c8f5 g1f3 e7e6 f1e2 c6c5",
            "e2e4 d7d5 e4d5 d8d5 b1c3 d5a5 d2d4 g8f6 g1f3 c8f5",
            "e2e4 g7g6 d2d4 f8g7 b1c3 d7d6 g1f3 g8f6",
            "d2d4 d7d5 c2c4 e7e6 b1c3 g8f6 c1g5 f8e7 e2e3 e8g8 g1f3 h7h6",
            "d2d4 d7d5 c2c4 e7e6 g1f3 g8f6 g2g3 f8e7 f1g2 e8g8 e1g1",
            "d2d4 d7d5 c2c4 c7c6 g1f3 g8f6 b1c3 d5c4 a2a4 c8f5 e2e3 e7e6",
            "d2d4 d7d5 c2c4 c7c6 g1f3 g8f6 e2e3 c8f5 b1c3 e7e6",
            "d2d4 d7d5 c2c4 d5c4 g1f3 g8f6 e2e3 e7e6 f1c4 c7c5 e1g1 a7a6",
            "d2d4 g8f6 c2c4 e7e6 b1c3 f8b4 e2e3 e8g8 f1d3 d7d5 g1f3 c7c5",
            "d2d4 g8f6 c2c4 e7e6 g1f3 b7b6 g2g3 c8b7 f1g2 f8e7 e1g1 e8g8",
            "d2d4 g8f6 c2c4 g7g6 b1c3 f8g7 e2e4 d7d6 g1f3 e8g8 f1e2 e7e5 e1g1 b8c6",
            "d2d4 g8f6 c2c4 g7g6 b1c3 d7d5 c4d5 f6d5 e2e4 d5c3 b2c3 f8g7",
            "d2d4 g8f6 c2c4 c7c5 d4d5 e7e6 b1c3 e6d5 c4d5 d7d6",
            "d2d4 g8f6 g1f3 e7e6 c1f4 c7c5 e2e3 b8c6 c2c3 d7d5",
            "d2d4 f7f5 g2g3 g8f6 f1g2 g7g6 g1f3 f8g7 e1g1 e8g8 c2c4 d7d6",
            "c2c4 e7e5 b1c3 g8f6 g1f3 b8c6 g2g3 d7d5 c4d5 f6d5 f1g2 d5b6",
            "c2c4 g8f6 b1c3 e7e6 e2e4 c7c5 e4e5 f6g8",
            "c2c4 c7c5 b1c3 b8c6 g2g3 g7g6 f1g2 f8g7 g1f3 e7e6",
            "g1f3 d7d5 g2g3 g8f6 f1g2 g7g6 e1g1 f8g7 d2d3 e8g8",
            "g1f3 g8f6 c2c4 g7g6 b1c3 f8g7 e2e4 d7d6 d2d4 e8g8",
        };

        public static string Proposer(List<string> joues, Random rnd)
        {
            if (joues.Count >= 16) return null;
            var possibles = new List<string>();
            foreach (var l in Lignes)
            {
                var c = l.Split(' ');
                if (c.Length <= joues.Count) continue;
                bool ok = true;
                for (int i = 0; i < joues.Count; i++) if (c[i] != joues[i]) { ok = false; break; }
                if (ok) possibles.Add(c[joues.Count]);
            }
            if (possibles.Count == 0) return null;
            return possibles[rnd.Next(possibles.Count)];     // plus une suite est fréquente dans le livre, plus elle est choisie
        }
    }
}
