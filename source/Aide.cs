using System.Drawing;
using System.Windows.Forms;

namespace EchecsDames
{
    static class Aide
    {
        public const string Texte =
@"ÉCHECS ET DAMES, VERSION 1.2

Deux jeux de plateau au clavier, pour NVDA et JAWS : les échecs et les dames internationales sur 100 cases.
Tout ce que le jeu annonce passe par votre lecteur d'écran, avec votre voix habituelle. Sans lecteur d'écran, la voix de Windows prend le relais.
Appuyez sur Échap pour fermer cette aide.

LE MENU

À l'ouverture, le jeu affiche une page vide. Alt ou F10 ouvre le menu.
Menu Fichier :
- Nouvelle partie : Échecs ou Dames, puis contre l'ordinateur ou à deux joueurs sur le même ordinateur. Aux échecs, quatre niveaux : débutant, moyen, expert et maître. Aux dames, trois : débutant, moyen et expert.
- Rejouer au même jeu : Ctrl+N.
- Sauvegarder la partie : Ctrl+S. Reprendre la partie sauvegardée : Ctrl+O.
  En quittant pendant une partie, le jeu propose de la sauvegarder. Au lancement suivant, il propose de la reprendre.
- Quitter : Ctrl+Q.
Menu Partie : toutes les touches d'information décrites plus bas, plus Annuler le dernier coup (Ctrl+Z), Retourner le plateau (Ctrl+T) et Abandonner (Ctrl+R).
Menu Options :
- Votre couleur contre l'ordinateur : blancs, noirs ou au hasard. Elle compte à partir de la partie suivante.
- Annoncer la pièce avant la case : par défaut, le jeu dit « e4, cavalier blanc ». Avec cette option, il dit « cavalier blanc, e4 ».
- Sons : active ou coupe les petits sons du jeu.

LES DEUX ZONES

Pendant une partie, l'écran a deux zones. Tab passe de l'une à l'autre.
1. Le plateau : l'échiquier ou le damier. C'est là qu'on joue.
2. La liste des coups joués, du premier au dernier. Flèche haut et flèche bas la parcourent.

SE DÉPLACER SUR LE PLATEAU

Le plateau est toujours présenté de votre côté : vos pièces sont en bas, flèche haut va vers l'adversaire.
- Les flèches déplacent le curseur d'une case. Le jeu annonce la case et ce qu'elle contient.
- Les diagonales : Origine (haut gauche), Page précédente (haut droite), Fin (bas gauche), Page suivante (bas droite). C'est la disposition du pavé numérique : 7, 9, 1 et 3.
- Un son grave signale le bord du plateau.
Aux échecs, tapez une lettre puis un chiffre pour sauter directement à une case : e puis 4 va en e4. Un chiffre seul change de rangée sans changer de colonne.
Aux dames, seules les 50 cases foncées comptent. Flèche gauche et flèche droite passent à la case foncée voisine de la même rangée ; flèche haut et flèche bas passent à la rangée voisine. Tapez le numéro d'une case pour y sauter : 2 puis 3 va en 23.

JOUER UN COUP

1. Placez le curseur sur votre pièce et appuyez sur Entrée ou Espace. Le jeu annonce la pièce sélectionnée et toutes ses destinations possibles.
2. Allez sur la case d'arrivée et appuyez de nouveau sur Entrée. Pendant ce trajet, le jeu ajoute « possible » aux cases où la pièce peut aller.
Appuyez sur Échap, ou sur Entrée sur la pièce elle-même, pour annuler la sélection. Entrée sur une autre de vos pièces la sélectionne à la place.
Aux échecs, quand un pion arrive au bout, un petit menu demande la pièce de promotion : dame, cavalier, tour ou fou.
Pour roquer, sélectionnez le roi et amenez-le deux cases à côté : g1 pour le petit roque des blancs, c1 pour le grand roque.
Aux dames, pour une rafle de plusieurs pièces, il suffit d'indiquer la case d'arrivée. Si plusieurs rafles différentes mènent à la même case, un petit menu vous demande laquelle jouer.
Contre l'ordinateur, il répond aussitôt, et son coup est annoncé après le vôtre.

LES TOUCHES D'INFORMATION

- F2 : où en est la partie : à qui de jouer, le dernier coup, un échec éventuel, une prise obligatoire.
- F3 : vos pièces et leurs cases. Maj+F3 : les pièces de l'adversaire.
- F4 : sur une de vos pièces, toutes les cases où elle peut aller. Sur une case vide ou adverse, les pièces qui peuvent y venir.
- F5 : lire la rangée du curseur. Maj+F5 : aux échecs, lire la colonne ; aux dames, lire les deux diagonales qui passent par la case.
- F6 : bilan des pièces : aux échecs, les pièces prises de chaque côté et l'avance en points ; aux dames, le nombre de pions et de dames de chaque camp.
- F7 : aux échecs, quelles pièces blanches et noires contrôlent la case du curseur ; très utile pour savoir si une case est défendue. Aux dames, la liste de tous les coups possibles.
- F8 : conseil de l'ordinateur : il réfléchit deux secondes et vous propose un coup.
- F9 : répéter la dernière annonce.
- F11 : couleur de la case du curseur, blanche ou noire. Repère utile : a1 est une case noire, et la dame se place au départ sur la case de sa couleur.
- Ctrl+Z : annuler le dernier coup. Contre l'ordinateur, son coup est annulé aussi, et c'est de nouveau à vous.
- Ctrl+T : retourner le plateau.

LES SONS

- Petit toc : une pièce est posée.
- Deux notes qui descendent : une prise.
- Trois notes aiguës : échec.
- Arpège qui monte : promotion, ou pion qui devient dame.
- Son grave : bord du plateau.
- Deux notes graves : coup impossible.
Une mélodie annonce la fin de la partie : victoire, défaite ou nulle.

LES NIVEAUX

Aux échecs, les niveaux ont été mesurés en faisant jouer l'ordinateur contre le programme Stockfish réglé à des forces Elo connues. Ces chiffres sont des ordres de grandeur, à 150 points près environ.
- Débutant : nettement en dessous du niveau moyen (il n'a pas pu être mesuré : Stockfish ne descend pas sous 1320). Il regarde à peine plus loin que le coup suivant et se trompe souvent. Idéal pour apprendre.
- Moyen : environ 1250 Elo. Il réfléchit environ une seconde et varie son jeu.
- Expert : environ 1950 à 2000 Elo, le niveau d'un très bon joueur de club. Il répond très vite, calcule avec soin et connaît les grandes ouvertures.
- Maître : toute la force du programme, jusqu'à quatre secondes par coup. Environ 2600 Elo d'après les mesures : réservé aux très forts joueurs.
Aux dames : débutant, moyen (environ une seconde par coup) et expert (jusqu'à quatre secondes par coup).
Le conseil de la touche F8 utilise toujours la force maître.

RÈGLES DES ÉCHECS

Chaque joueur a 16 pièces : un roi, une dame, deux tours, deux fous, deux cavaliers et huit pions. Les blancs commencent.
- Le roi avance d'une case dans toutes les directions. Il ne doit jamais rester en échec.
- La dame va aussi loin qu'elle veut en ligne droite et en diagonale.
- La tour va aussi loin qu'elle veut en ligne droite. Le fou, en diagonale.
- Le cavalier saute en L : deux cases dans un sens, puis une sur le côté. Il passe par-dessus les autres pièces.
- Le pion avance d'une case tout droit, ou de deux depuis sa case de départ. Il prend en diagonale, d'une case vers l'avant.
Coups spéciaux :
- Le roque : le roi va deux cases vers une tour, et la tour passe de l'autre côté du roi. Il faut que ni le roi ni cette tour n'aient bougé, que les cases entre eux soient vides, et que le roi ne soit pas en échec, ne traverse pas et n'arrive pas sur une case attaquée.
- La prise en passant : quand un pion avance de deux cases et s'arrête à côté d'un pion adverse, celui-ci peut le prendre comme s'il n'avait avancé que d'une case, mais seulement au coup suivant.
- La promotion : un pion qui atteint la dernière rangée devient une dame, une tour, un fou ou un cavalier.
Fin de partie :
- Échec et mat : le roi est attaqué et ne peut pas s'échapper. Celui qui fait mat gagne.
- Pat : le joueur au trait n'est pas en échec mais n'a aucun coup possible. Partie nulle.
- Partie nulle aussi après la même position répétée trois fois, après cinquante coups de chaque côté sans prise ni coup de pion, ou quand il ne reste plus assez de pièces pour faire mat.

RÈGLES DES DAMES INTERNATIONALES

Le damier a 100 cases, dont 50 foncées numérotées de 1 à 50. La case 1 est en haut à gauche du côté des noirs, la case 50 en bas à droite du côté des blancs. Chaque joueur a 20 pions. Les noirs occupent les cases 1 à 20, les blancs les cases 31 à 50. Les blancs commencent.
- Le pion avance d'une case en diagonale, vers l'avant seulement.
- La prise est obligatoire. Un pion prend en sautant par-dessus une pièce adverse voisine, en avant comme en arrière, si la case juste derrière est libre.
- Une prise peut continuer : c'est une rafle. Les pièces prises ne sont retirées qu'à la fin, et on ne peut pas sauter deux fois la même pièce.
- Prise majoritaire : il faut toujours choisir la rafle qui prend le plus de pièces. Une dame compte comme un pion.
- Un pion qui termine son coup sur la dernière rangée devient dame. S'il ne fait que la traverser au milieu d'une rafle, il reste pion.
- La dame se déplace aussi loin qu'elle veut en diagonale, en avant comme en arrière. Elle prend à distance et peut s'arrêter sur n'importe quelle case libre après la pièce prise.
Fin de partie :
- Le joueur qui ne peut plus jouer, parce qu'il n'a plus de pièces ou qu'elles sont toutes bloquées, a perdu.
- Partie nulle si la même position revient trois fois, ou après 25 coups de chaque côté joués seulement avec des dames, sans prise.

SAUVEGARDE

Une seule partie est gardée à la fois : la dernière sauvegardée. Elle est effacée quand la partie se termine.
Vos options et votre partie sont rangées dans le dossier EchecsDames de votre profil Windows (AppData, Roaming).
";

        public static void Afficher(IWin32Window parent)
        {
            using (var f = new Form())
            {
                f.Text = "Aide d'Échecs et Dames";
                f.ClientSize = new Size(760, 580);
                f.StartPosition = FormStartPosition.CenterParent;
                f.KeyPreview = true;
                f.ShowInTaskbar = false;
                var t = new TextBox
                {
                    Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill,
                    Text = Texte.Replace("\r\n", "\n").Replace("\n", "\r\n"), Font = new Font("Segoe UI", 11f),
                    AccessibleName = "Aide", BackColor = SystemColors.Window
                };
                var fermer = new Button { Text = "Fermer", Dock = DockStyle.Bottom, DialogResult = DialogResult.Cancel };
                f.Controls.Add(t); f.Controls.Add(fermer);
                f.CancelButton = fermer;
                f.Shown += (s, e) => { t.Focus(); t.SelectionStart = 0; t.SelectionLength = 0; };
                f.ShowDialog(parent);
            }
        }
    }
}
