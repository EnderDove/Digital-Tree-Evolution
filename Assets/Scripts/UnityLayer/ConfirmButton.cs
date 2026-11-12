using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DigitalTrees.View
{
    /// Подтверждение без модального окна: первое нажатие «взводит» кнопку на 3 секунды,
    /// второе в этот срок вызывает Confirmed (§15.5: сброс к умолчанию спрашивает подтверждение).
    [RequireComponent(typeof(Button))]
    public sealed class ConfirmButton : MonoBehaviour
    {
        [SerializeField] TMP_Text label;
        [SerializeField] string idleText = "Сбросить к умолчанию";
        [SerializeField] string armedText = "Нажмите ещё раз";

        public event Action Confirmed;
        bool armed;
        float armedUntil;

        void Awake()
        {
            GetComponent<Button>().onClick.AddListener(OnClick);
            Disarm();
        }

        void OnClick()
        {
            if (armed && Time.unscaledTime <= armedUntil)
            {
                Disarm();
                if (Confirmed != null) Confirmed();
                return;
            }
            armed = true; armedUntil = Time.unscaledTime + 3f;
            label.SetText(armedText); label.color = UiTheme.Warn;
        }

        void Update() { if (armed && Time.unscaledTime > armedUntil) Disarm(); }
        void OnDisable() { Disarm(); }

        void Disarm()
        {
            armed = false;
            label.SetText(idleText); label.color = UiTheme.Text;
        }
    }
}