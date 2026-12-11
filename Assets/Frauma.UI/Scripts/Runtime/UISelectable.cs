using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using UnityEngine.EventSystems;

namespace Frauma.UI {
	public class UISelectable : Selectable, ISubmitHandler {

		public GameObject hint;
		public UnityEvent OnClick, OnLeft, OnRight;

		public bool isSelected;

		public override void OnSelect(BaseEventData eventData) {
			base.OnSelect(eventData);

			if (hint != null) {
				hint.SetActive(true);
			}
			isSelected = true;
		}

		public override void OnDeselect(BaseEventData eventData) {
			base.OnDeselect(eventData);
			isSelected = false;

			if (hint != null) {
				hint.SetActive(false);
			}
		}

		public void OnSubmit(BaseEventData eventData) {
			OnClick?.Invoke();
		}

		public override void OnMove(AxisEventData eventData) {
			base.OnMove(eventData);

			if (!isSelected) return;

			switch (eventData.moveDir) {
				case MoveDirection.Left:
					OnLeft?.Invoke();
					eventData.Use(); // IMPORTANT: prevents navigation to another UI element
					break;

				case MoveDirection.Right:
					OnRight?.Invoke();
					eventData.Use();
					break;
			}
		}
	}
}
