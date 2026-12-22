# ADR 0032 — Astuces de l'assistant : « Claude peut remplir cette page »

Statut : accepté, 2026-12-07. Maquette validée le 2026-12-07 sur le canevas des maquettes (« Astuces de l'assistant —
ordinateur » et « — smartphone »). Livré en code le 2026-12-07. Complète l'[ADR 0011](0011-conversational-assistant-mcp.md)
(assistant par MCP) et suit l'[ADR 0016](0016-angular-material-ui-kit.md) (UI kit) et l'[ADR 0023](0023-navigation-and-day.md)
(barre d'onglets, bouton « + », panneau latéral).

## Contexte

Claude lit et remplit presque tous les modules par le connecteur MCP, mais rien dans l'appli ne le rappelle : on ouvre une
page vide et on la remplit à la main, sans penser qu'une phrase à Claude suffirait. L'utilisateur veut un rappel discret,
« un peu comme le trombone des premiers Word », visible sans gêner l'écran.

## Décision

- **Une étincelle** (couleur tertiaire du thème) sur chaque page du menu où Claude peut agir. Sur ordinateur, une pastille
  flottante fixée en bas à droite (à gauche du panneau latéral quand il est ouvert), qui flotte doucement ; sans animation si le
  système demande moins de mouvement. Sur téléphone, un bouton de la barre du haut, à côté de la cloche : en bas à gauche, elle
  recouvrait des boutons de la page.
- **Une bulle** au-dessus de la pastille (sous la barre du haut sur téléphone) : « Claude peut remplir cette page », puis un à trois exemples de demandes propres à la
  page. Toucher un exemple ouvre une nouvelle discussion claude.ai avec la demande déjà tapée (`https://claude.ai/new?q=…`), à
  ajuster avant d'envoyer ; l'icône à côté copie seulement le texte. Certains exemples gardent un emplacement à remplir
  (« [colle l'adresse] »).
- **Première visite d'une page** : la bulle s'ouvre seule après une seconde, une fine barre montre le temps restant, et elle se
  replie au bout de 9 secondes, sauf si on la survole ou y entre au clavier. Ensuite elle ne s'ouvre qu'en touchant la pastille.
  Échap ou un clic ailleurs la replient.
- **Masquer** : « Ne plus montrer ici » retire la pastille de la page ; Paramètres → Assistants connectés a un interrupteur
  « Astuces de l'assistant », la liste des pages masquées (un clic les remontre) et « Revoir toutes les astuces » (tout
  réactivé, chaque bulle se rouvre une fois).
- **Claude pas encore relié** (aucune connexion dans `/api/account/connections`) : la bulle le dit et mène aux Paramètres.
- **Où** : les pages du menu des modules (Alimentation, Sport, Tâches, Santé, Budget, Lecture, Films et séries, Jeux de société),
  pas leurs fiches ; ni Aujourd'hui, ni Maintenant, ni Paramètres, ni VO2max ni Garmin. La liste et les exemples sont dans
  `src/frontend-angular/src/app/shared/assistant-tips/assistant-tips.ts`.
- **Choix retenus sur l'appareil** (`localStorage`), sans backend ni migration : masquer sur l'ordinateur ne masque pas sur le
  téléphone.

## Conséquences

- Un ajout d'outil MCP ou de page peut appeler un nouvel exemple ; un test vérifie que chaque page à astuce est une page du menu.
- Le lien vers claude.ai est un simple lien de l'interface : l'API n'appelle toujours aucun fournisseur d'IA.
- Sur iPhone, l'adresse claude.ai peut s'ouvrir dans Safari plutôt que dans l'app Claude ; la copie reste possible.
