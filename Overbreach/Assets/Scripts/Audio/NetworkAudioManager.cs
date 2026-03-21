using Enums;
using Models;
using Normal.Realtime;
using UnityEngine;
using VContainer;

namespace Audio
{
    public class NetworkAudioManager : RealtimeComponent<AudioModel>
    {
        private AudioPoolManager _poolManager;

        [Inject]
        public void Construct(AudioPoolManager poolManager)
        {
            _poolManager = poolManager;
        }

        // --- SENDERS (Host veya Yetkili Client Çağırır) ---
        public void BroadcastPlaySound(SoundType type, Vector3 pos, int attachedEntityId = 0)
        {
            if (model == null) return;

            model.soundTypeId = (int)type;
            model.position = pos;
            model.attachedEntityId = attachedEntityId;
            model.playTriggerCounter++;
        }

        public void BroadcastStopSound(SoundType type, int attachedEntityId)
        {
            if (model == null) return;
            
            model.soundTypeId = (int)type;
            model.attachedEntityId = attachedEntityId;
            model.stopTriggerCounter++;
        }

        // --- RECEIVERS ---
        protected override void OnRealtimeModelReplaced(AudioModel previousModel, AudioModel currentModel)
        {
            if (previousModel != null)
            {
                previousModel.playTriggerCounterDidChange -= OnPlayTriggered;
                previousModel.stopTriggerCounterDidChange -= OnStopTriggered;
            }

            if (currentModel != null)
            {
                currentModel.playTriggerCounterDidChange += OnPlayTriggered;
                currentModel.stopTriggerCounterDidChange += OnStopTriggered;
            }
        }

        private void OnPlayTriggered(AudioModel model, int value)
        {
            _poolManager.PlayLocalSound((SoundType)model.soundTypeId, model.position, model.attachedEntityId);
        }

        private void OnStopTriggered(AudioModel model, int value)
        {
            _poolManager.StopLocalSound((SoundType)model.soundTypeId, model.attachedEntityId);
        }
        
        public void BroadcastSpecialMinionSpawn(Team spawnerTeam, MinionType type)
        {
            if (model == null) return;
    
            // Modeli güncelle (Team ID ve Minion Type'ı cast ederek veya property ekleyerek tutabilirsin)
            // Örnek basit kullanım için sadece Golem trigger'ı varsayalım:
            model.attachedEntityId = (int)spawnerTeam; // Geçici olarak team id'yi burada tutuyoruz
            model.playTriggerCounter++;                // Bunu Golem trigger'ına çevirmelisin
        }
    }
}