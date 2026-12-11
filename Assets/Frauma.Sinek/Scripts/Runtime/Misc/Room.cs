using System.Collections.Generic;
using UnityEngine;
using Frauma.Core;

namespace Frauma.Sinek {
	/// <include file='Docs/docs.xml' path='docs/member[@name="Room"]/*'/>
	public class Room : BoundingShape {

		[SerializeField] private string nodeGuid;

		[Tooltip("Objects toggled on/off with this room. Do not include this object itself - it must stay active.")]
		[SerializeField] private List<GameObject> objects = new();

		public string NodeGuid => nodeGuid;

		public void Enter() {
			if (LevelManager.Instance != null) LevelManager.Instance.Rooms.EnterRoom(nodeGuid);
		}

		public void Exit() {
			if (LevelManager.Instance != null) LevelManager.Instance.Rooms.ExitRoom(nodeGuid);
		}

		public void SetContentActive(bool active) {
			for (int i = 0; i < objects.Count; i++) {
				if (objects[i] != null) objects[i].SetActive(active);
			}
		}
	}
}
