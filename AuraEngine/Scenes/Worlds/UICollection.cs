using AuraEngine.Framework;
using AuraEngine.Framework.Input;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.SimpleControls;
using Microsoft.Xna.Framework;
using System.Collections.Generic;

namespace AuraEngine.Scenes.Worlds;

public class UICollection : GameObject<IWorldSceneData>
{
    public UICollection()
    {
        this.UpdateOrder = TreeUpdateOrder.SelfLast;
    }
     
    public IControl? MouseOnTarget { get; private set; }

    private class ControlEntry
    {
        public bool Updated { get; set; } = true;
        public required IControl Control { get; set; }
    }

    private readonly LinkedList<ControlEntry> _controlOrders = [];
    private readonly Dictionary<IControl, LinkedListNode<ControlEntry>> _rootControls = [];

    private readonly List<IGameObject> _extracter = [];
    private readonly HashSet<IControl> _hittedControls = [];

    public override void Update(IFrameEventArgs args)
    {
        this.MouseOnTarget = null;
        this._extracter.Clear();
        this.Extract(this._extracter);
        foreach (var child in this._extracter)
        {
            if (child is not IControl control) continue;
            if (!this._rootControls.TryGetValue(control, out var node))
            {
                this._controlOrders.AddFirst(new ControlEntry() { Control = control });
                this._rootControls.Add(control, this._controlOrders.First!);
            }
            else
            {
                this._rootControls[control].Value.Updated = true;
            }
        }

        // remove all controls which are not updated 
        var currentNode = this._controlOrders.First;
        while (currentNode != null)
        {
            var nextNode = currentNode.Next;
            if (!currentNode.Value.Updated)
            {
                this._controlOrders.Remove(currentNode);
                this._rootControls.Remove(currentNode.Value.Control);
            }
            currentNode = nextNode;
        }

        // place the clicked control to front
        if (MouseSystem.IsLeftReleasing())
        {
            this._hittedControls.Clear();
            // find all clicked controls
            foreach (var child in this._extracter)
            {
                if (child is not IControl control) continue;
                if (!control.MouseHover) continue;
                var cur = control;
                while (cur.Father != null) cur = cur.Father;
                this._hittedControls.Add(control);
            }
            // find the first clicked control
            currentNode = this._controlOrders.First;
            while (currentNode != null)
            {
                if (this._hittedControls.Contains(currentNode.Value.Control))
                    break;
                currentNode = currentNode.Next;
            }
            // if found, move it to the most front
            if (currentNode != null)
            {
                var tar = currentNode.Value;
                _controlOrders.Remove(currentNode);
                _controlOrders.AddFirst(tar);
            }
        }

        foreach(var entry in this._controlOrders)
        {
            entry.Updated = false;
            if(entry.Control.MouseHover)
                this.MouseOnTarget ??= entry.Control;
        }
    }
}