using NetworkModels;
using UnityEngine;
using Normal.Realtime;

[RequireComponent(typeof(RealtimeView))]
public class CombatBroadcaster : RealtimeComponent<CombatModel>
{
    // Singleton benzeri erişim için statik event (Tüm broadcasterları dinlemek yerine)
    // Ama Normcore'da her instance ayrıdır, bu yüzden yerel bir event kullanacağız.
    // Sahneye koyacağımız "CombatManager" bu eventleri dinleyecek.
    
    public delegate void                       AttackAnnouncedHandler(int targetID, float damage, int damageType);
    public static event AttackAnnouncedHandler OnGlobalAttackAnnounced;

    // --- SENDER (Saldıran Kişi Çağırır) ---
    public void AnnounceAttack(int targetClientID, float damage, int type = 0)
    {
        // Sadece kendi modelime yazabilirim
        if (!realtimeView.isOwnedLocallySelf) return;

        model.targetClientID = targetClientID;
        model.damageAmount   = damage;
        model.damageType     = type;
        
        // Trigger'ı artırarak değişikliği bildir
        model.attackTrigger++;
    }

    // --- RECEIVER (Tüm Clientlar Bunu Duyar) ---
    protected override void OnRealtimeModelReplaced(CombatModel previousModel, CombatModel currentModel)
    {
        if (previousModel != null)
        {
            previousModel.attackTriggerDidChange -= OnAttackTriggerChanged;
        }

        if (currentModel != null)
        {
            currentModel.attackTriggerDidChange += OnAttackTriggerChanged;
        }
    }

    private void OnAttackTriggerChanged(CombatModel model, int value)
    {
        // Birisi (bu broadcaster'ın sahibi) bir saldırı duyurusu yaptı!
        // Bunu global sisteme bildiriyoruz.
        OnGlobalAttackAnnounced?.Invoke(model.targetClientID, model.damageAmount, model.damageType);
    }
}
