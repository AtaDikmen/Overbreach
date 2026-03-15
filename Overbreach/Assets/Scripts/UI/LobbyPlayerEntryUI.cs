using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UI
{
    public class LobbyPlayerEntryUI : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI nameText;
        [SerializeField] private TextMeshProUGUI classText;
        [SerializeField] private Image           readyIndicator;

        public void UpdateData(string pName, int classId, bool isReady)
        {
            if(nameText) nameText.text = pName;

            // İleride Class Data'dan sınıf ismini alabilirsin (Örn: 0=Warrior, 1=Archer)
            if(classText) classText.text = "Class: " + classId;

            if(readyIndicator)
                readyIndicator.color = isReady ? Color.green : Color.red;
        }
    }
}
