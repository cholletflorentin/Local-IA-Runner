# Liste des demandes à reprendre plus tard

Ce fichier conserve la liste de demandes de l’utilisateur pour une prochaine phase. Cette mise à jour ne réalise que le téléchargement de modèles GGUF depuis Hugging Face, le modèle d’essai au premier démarrage, le réglage des fonctions vocales et les corrections de compaction/suivi demandées ensuite.

1. Pouvoir afficher le contexte utilisé et le contexte restant.
2. Ajouter une compaction du contexte par le modèle qui mène la discussion.
3. Avec le clic droit, pouvoir modifier le modèle de la conversation.
4. Améliorer les outils, actuellement trop confus, en s’inspirant si c’est open source de Bionic qui les gère mieux.
5. Ajouter un mode semi-léger personnalisable : choisir les outils activés et les prompts de nommage utilisés.
6. Pouvoir désactiver le nommage des conversations.
7. Pouvoir transférer une requête à un autre modèle sans avoir à la copier.
8. Corriger le gras lorsque le marqueur `**xx**` et l’indicateur `'xx'` sont présents ensemble : les deux formats doivent être pris en compte.
9. Ajouter un mode serveur où les discussions sont suivables depuis une interface serveur distincte et gérables à la fois par l’API et par l’interface. L’utilisateur doit pouvoir choisir le modèle, le contexte activé et les autres options comme avec l’API.
10. Détecter la prise en charge GPU/CUDA afin de décharger le CPU lorsque c’est possible.
11. Permettre de renommer les discussions, d’en épingler certaines au-dessus des autres et de créer des groupes de discussions.
12. En cas d’erreur de contexte qui arrête directement le modèle, indiquer que la limite de contexte est probablement en cause plutôt que d’afficher aucune erreur.
13. Améliorer les boutons qui sont moches ou bugués.
14. Garder ces demandes pour une phase de travail ultérieure.
15. Si le début d’un bloc de code est présent mais qu’il manque le marqueur de fin, reconnaître quand même comme code copiable et téléchargeable le contenu supposé du bloc.
16. Si l’en-tête de code est présent, afficher la boîte de code au fur et à mesure de la génération et l’enlever si nécessaire.
17. Ajouter une fonction de dictée avec les modèles vocaux.
18. Ajouter la prise en charge des modèles au format Safetensors.
19. Ajouter dans les outils un téléchargement automatique de modèles d’IA depuis Hugging Face, sans manipulation manuelle. (Le téléchargement GGUF demandé est implémenté dans cette mise à jour; Safetensors reste à faire.)
20. Garder les autres demandes pour les prochaines étapes.
21. Corriger l’indicateur d’état sous la zone d’envoi : la réflexion doit passer à « en train de répondre » lorsqu’elle est terminée; le texte près du point vert doit afficher la dernière action; remplacer « Aucun modèle » par une information utile, par exemple le dernier outil utilisé ou l’état courant.
22. Prendre en charge les tableaux Markdown au lieu de les afficher comme du texte brut.
23. Ajouter une file de messages qui permet de programmer l’envoi des messages suivants.
24. Ajouter dans les paramètres l’option de transmettre au modèle la date et l’heure actualisées.
25. Sur grand écran, aligner les messages de l’utilisateur près du bord de l’application au lieu de les centrer dans l’écran.
26. Permettre de créer une branche (fork) de discussion et de supprimer un message.
27. Ajouter un bouton « Exécuter » à côté de « Télécharger » et « Copier » pour les blocs de code.
28. Ajouter dans les paramètres une option de génération d’image par les LLM.
29. Ne plus lancer l’analyse depuis la racine au démarrage.
30. Au premier démarrage, proposer comme premier modèle téléchargeable depuis Hugging Face Qwen3-0.6B en Q6 ou Q4, avec possibilité de passer cette étape. (Cette proposition avec téléchargement direct est implémentée dans cette mise à jour.)
31. Dans le menu clic droit, ajouter un contexte personnalisé définissable pour une conversation, afin que seule cette conversation ait un contexte différent de celui défini dans les paramètres.

Note de l’utilisateur : « Ce document a été écrit sur plusieurs jours, donc si des demandes sont en double, ce n’est pas impossible car non relu. »

## Prompt d’origine conservé

```text
app fix :
1. pouvoir afficher le context utilié restant
2. ajouter une compaction du context par le model qui fait le disscusion
3. avec le clic droit pouvoir modifier le model de la conversation
4. améliorer les outils car trop confue en s'inspirant si opensource de bionic qui les gére bien mieux
5. ajouter un mode semi-léger personalisable ou sois que les outils sont activé et encore que se définie par l'utilisateur sois que les prompt de nommage
6. pouvoir désativer le nommage des conversation
7. pouvoir transferer a un autre model une requete en sans avoir a la copier
8. fix le fait que si c'est du gras avec l'indiczteur **xx** plus l'indicateur 'xx' alors un seul est pris en compte
9. ajouter le mode server ou les disscusion son suivable depuis l'interface du server qui doit etre différante et les disscution doivent pouvoir etre géré par l'api du server et part l'interfance ou l'utilisateur peut choisir le model, le context activé, ect... comme via l'api
10. fair que si détécté, prise en charge GPU et cuda pour décharger le cpu
11. ajouter une fonctionnalité pour que l'utilisateur puisse renommé les discution et épingler sertaine pour que elle apparaisse au dessu des autres et creer des groupe de disscution
12. en cas ou out of context qui signerait l'arrait direct du model, signé que le context est en cause plutot que aucune erreur
13.améliorer les boutons qui sont moches et bugger
14.avec sa tu a asser de boulot
15. si meme que le début du code est encadrée mais qu'il n'y a pas de marqueur de fin, si le model termine sur le code supposé sans marquer alors noté quand meme comme du code copiable/télécharable.
16. si l'entete du code est donné, au lieu d'afficher la boite de code apres l'écriture, l'afficher au fure et a mesure et l'enlever si néssesaire
17. ajouter une fonction dicté avec les model de voix.
18. ajouter une prise en charge des model au format safetensors.
19. un des plus important : ajouter un téléchargement dans les outils pour sans avoir a faire de manip, télécharger automatiquement les model d'ia depuis hugging face.
20. la c'est vraiment la fin je crois et bonne chance.
21. le reflexion en cours en bas ne passe jamais a en train de réponde meme quand la reflexion est terminé et
    un petit text est en dessu du bouton envoyé :
    1. le 1er text dis la derniere action affiché a coté du poit vert qui clinote mais le text du bas ne se mes pas a jour
    2. le 2eme dis toujour et en tout circonstance Aucun model
    Eneleve cette barre ou mes y des info un peut plus importante comme pour la barre qui se mes pas a jour le dernier outils utilisé dans le thinking/reponse en cours et a la place du aucun model je sais pas.
    Je t'ai liste tout les demande, ne te lance pas directement dans le safetensors et le refonte graphique ou les demande comme celle-ci comme par les patch/petit fonctionnalité, publie une relese puis je te dirait quand commancé le gros travaille
22. les tableau ne sont pas supporté et sont affiché simplement
23. ajoute aussi que l'on puisse faire une file de message pour pouvoir envoyé a la suite meme quand on est pas la.
24. ajoute que dans les parametre, la date et l'heure sois possible a donner au model et mis a jour.
25. sur les grand écran, le message de l'utilisateur est au milieu de l'ecran pas au bort de l'app
26. ajoute le fais que l'on puisse fork un chat et supprimer un message
27. ajoute executer sur le code a coter de télécharger / copier
28. il n'y a pas d'option génération d'image par les llm dans les parametre
29. enleve analyser depuis la racine au démarage sa sert a rien.
30. au 1er démarrage, ajoute comme 1er model téléchargable depuis huggingface Qwen3-0.6B en Q6/q4 skipable pour fair tester l'application.
Note: ce document a ete ecrit sur plusieur jour donc si des demande sont en double c'est pas impossible car non relu
31. dans le clic droit ajoute un context personalisé définisable si on veut que selement se model ai un context différant de celui défini par les parametres on va l'utilier plus tard, et pour cette maj j'aimerais que tu ajoute les fonctionnlité lié a hugging face
```
