using System;
using Character.Combat;
using Cysharp.Threading.Tasks;
using Enums;
using UnityEngine;
using UnityEngine.UIElements;

namespace UI.Modals
{
    public class SuggestionModal : UIModal
    {
        public override UIModalType ModalType => UIModalType.Suggestion;

        private enum State { Editing, Sending, Failed, Sent }
        private State                       _state;
        private VisualElement               _root;
        private TextField                   _input;
        private Button                      _submit, _cancel;
        private Func<string, UniTask<bool>> _send;
        private string                      _submitText = "Submit", _cancelText = "Cancel";
        private int                         _translationVersion;

        private void Awake()
        {
            var document = uiDocument.rootVisualElement;
            MenuLayout.BindDialog(document, TryCancel);
            _root                                      =  document.Q("Root");
            _root.Q("GoldPlate").generateVisualContent += MenuLayout.DrawPlate;
            _input                                     =  _root.Q<TextField>("Input_Suggestion");
            _submit                                    =  _root.Q<Button>("Btn_Submit");
            _cancel                                    =  _root.Q<Button>("Btn_Cancel");
            _input.RegisterValueChangedCallback(_ => UpdateInput());
            _submit.clicked += () => SubmitAsync().Forget();
            _cancel.clicked += Hide;
            base.Hide();
        }

        public void Open(Func<string, UniTask<bool>> send)
        {
            _send = send;
            base.Show();
            Render();
            if(_state == State.Editing || _state == State.Failed) _input.Focus();
            else _cancel.Focus();
        }

        public override void Hide()
        {
            base.Hide();
            if(_state == State.Sending) return;
            _state = State.Editing;
            _input.SetValueWithoutNotify(string.Empty);
        }

        public override bool TryCancel()
        {
            if(_root.style.display.value == DisplayStyle.None) return false;
            Hide();
            return true;
        }

        private async UniTask SubmitAsync()
        {
            if(_state == State.Sending || _state == State.Sent || _send == null) return;
            string text = _input.value?.Trim();
            if(string.IsNullOrEmpty(text)) return;
            _state = State.Sending;
            Render();
            bool sent = false;
            try
            {
                sent = await _send(text);
            }
            catch(Exception error)
            {
                Debug.LogException(error);
            }
            if(!this) return;
            _state = sent ? State.Sent : State.Failed;
            if(sent) _input.SetValueWithoutNotify(string.Empty);
            Render();
            if(_root.style.display.value != DisplayStyle.None)
            {
                if(sent) _cancel.Focus();
                else _input.Focus();
            }
        }

        private void UpdateInput()
        {
            var value = _input.value ?? string.Empty;
            _submit.SetEnabled((_state == State.Editing || _state == State.Failed) && !string.IsNullOrWhiteSpace(value));
            _root.Q<Label>("Count").text = value.Length + (SkillReadout.Turkish ? " karakter" : value.Length == 1 ? " character" : " characters");
        }

        private void Render()
        {
            bool tr      = SkillReadout.Turkish;
            bool sent    = _state == State.Sent;
            bool sending = _state == State.Sending;
            bool failed  = _state == State.Failed;
            _root.Q("ModalContainer").EnableInClassList("sent", sent);
            _root.Q("Editor").style.display = _submit.style.display = sent ? DisplayStyle.None : DisplayStyle.Flex;
            _root.Q("Thanks").style.display = sent ? DisplayStyle.Flex : DisplayStyle.None;
            _root.Q<Label>("Thanks").text   = tr ? "Geri bildirimin ulaştı. Teşekkürler!" : "Feedback received. Thank you!";
            _root.Q<Label>("Prompt").text   = tr ? "Overbreach’te neyi değiştirmek isterdin?" : "What would you change about Overbreach?";
            _input.textEdition.placeholder  = tr ? "Bir öneri paylaş veya karşılaştığın hatayı anlat…" : "Share an idea or describe a bug…";
            _input.isReadOnly               = sending;
            _cancel.text                    = sent || sending ? (tr ? "Kapat" : "Close") : _cancelText;
            _root.Q<Label>("SendLabel").text = sending ? (tr ? "Gönderiliyor…" : "Sending…") :
                failed                                 ? (tr ? "Tekrar dene" : "Retry") : _submitText;
            var status = _root.Q<Label>("Status");
            status.EnableInClassList("failed", failed);
            status.text = failed ? (tr ? "Gönderilemedi. Lütfen tekrar dene." : "Could not send. Please try again.") :
                (tr ? "Oyun sürümü ve platform bilgisi eklenir." : "Game version and platform are included.");
            UpdateInput();
        }

        protected override async UniTask TranslateUIAsync()
        {
            int version = ++_translationVersion;
            await UniTask.NextFrame();
            if(!this || version != _translationVersion) return;
            var title  = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "Suggestion_Title");
            var submit = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Login, "Submit");
            var cancel = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.General, "Cancel");
            if(!this || version != _translationVersion) return;
            _root.Q<Label>("Lbl_Title").text = title;
            _submitText                      = submit;
            _cancelText                      = cancel;
            Render();
        }
    }
}
