using Enums;
using UnityEngine;

namespace Helpers
{
    public class TeamVisuals : MonoBehaviour
    {
        [Header("Renderers")]
        [SerializeField] private Renderer[] teamRenderers;

        [Header("Materials")]
        [SerializeField] private Material blueTeamMaterial;
        [SerializeField] private Material redTeamMaterial;

        /// <summary>
        /// Takım bilgisine göre ilgili renderer'ların materyallerini günceller.
        /// GC oluşumunu engellemek için 'sharedMaterial' kullanılır.
        /// </summary>
        public void UpdateTeamVisuals(Team team)
        {
            if(teamRenderers == null || teamRenderers.Length == 0) return;

            var targetMaterial = team switch
                                 {
                                     Team.Blue => blueTeamMaterial,
                                     Team.Red  => redTeamMaterial,
                                     _         => null
                                 };

            if(targetMaterial == null) return;

            foreach(var r in teamRenderers)
            {
                if(r != null)
                    r.sharedMaterial = targetMaterial;
            }
        }
    }
}
