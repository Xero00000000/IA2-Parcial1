using System;
using UnityEngine;

namespace IA2
{
	public class EventFSM<T>
	{
		public State<T> Current { get { return current; } }
		private State<T> current;
		public State<T> any;

		public EventFSM(State<T> initial)
		{
			current = initial;
			current.Enter(default(T));
			this.any = any != null ? any : new State<T>("<any>");
			this.any.OnEnter += a => { throw new Exception("Can't make transition to fsm's <any> state"); };
		}

		public bool SendInput(T input)
		{
			State<T> newState;

			if (current.CheckInput(input, out newState) || any.CheckInput(input, out newState))
			{
				current.Exit(input);
				Debug.Log("FSM state: " + current.Name + "---" + input + "---> " + newState.Name);
				current = newState;
				current.Enter(input);
				return true;
			}
			return false;
		}


		public void Update()
		{
			current.Update();
		}

		public void LateUpdate()
		{
			current.LateUpdate();
		}

		public void FixedUpdate()
		{
			current.FixedUpdate();
		}
	}
}
