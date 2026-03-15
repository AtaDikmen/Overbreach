// using UnityEngine;
// using Core.Managers;
// using Enums;
// using UnityEngine.UI;
// using VContainer;
//
// namespace UI
// {
//     public class ClassSelectionUI : MonoBehaviour
//     {
//         [SerializeField] private GameObject contentRoot;
//
//         [Header("Feedback")]
//         [SerializeField] private Image blueTeamButtonImage;
//         [SerializeField] private Image redTeamButtonImage;
//         [SerializeField] private Color selectedColor = Color.yellow;
//         [SerializeField] private Color defaultColor  = Color.white;
//
//         private GameManager _gameManager;
//         private Team        _selectedTeam = Team.Neutral;
//
//         [Inject]
//         public void Construct(GameManager gameManager)
//         {
//             _gameManager = gameManager;
//         }
//
//         public void SetVisible(bool isVisible)
//         {
//             if(contentRoot != null) contentRoot.SetActive(isVisible);
//
//             if(isVisible)
//             {
//                 Cursor.lockState = CursorLockMode.None;
//                 Cursor.visible   = true;
//                 ResetSelection();
//             }
//         }
//
//         private void ResetSelection()
//         {
//             _selectedTeam = Team.Neutral;
//             if(blueTeamButtonImage) blueTeamButtonImage.color = defaultColor;
//             if(redTeamButtonImage) redTeamButtonImage.color   = defaultColor;
//         }
//
//         public void SelectBlueTeam()
//         {
//             _selectedTeam = Team.Blue;
//
//             if(blueTeamButtonImage) blueTeamButtonImage.color = selectedColor;
//             if(redTeamButtonImage) redTeamButtonImage.color   = defaultColor;
//         }
//
//         public void SelectRedTeam()
//         {
//             _selectedTeam = Team.Red;
//
//             if(blueTeamButtonImage) blueTeamButtonImage.color = defaultColor;
//             if(redTeamButtonImage) redTeamButtonImage.color   = selectedColor;
//         }
//
//         public void SelectWarrior() => AttemptSpawn(0);
//         public void SelectArcher()  => AttemptSpawn(1);
//         public void SelectMage()    => AttemptSpawn(2);
//
//         private void AttemptSpawn(int classIndex)
//         {
//             if(_selectedTeam == Team.Neutral)
//             {
//                 Debug.LogWarning("Lütfen önce bir takım seçiniz!");
//                 // Buraya ekranda "Takım Seçin!" diye bir text çıkartabilirsin.
//                 return;
//             }
//
//             _gameManager.SpawnPlayer(classIndex, _selectedTeam);
//         }
//     }
// }
