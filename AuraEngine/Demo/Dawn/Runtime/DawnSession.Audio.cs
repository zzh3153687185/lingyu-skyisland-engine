using AuraEngine.Framework;
using System.Collections.Generic;
using System.Linq;

namespace AuraEngine.Demo.Dawn.Runtime;

public sealed partial class DawnSession
{
    private readonly DawnAudio _audio = new();
    private readonly Dictionary<string,long> _audioObservedBatches=new();

    private void InitializeDawnAudio()
    {
        foreach(var device in _sim.State.Devices.Values)_audioObservedBatches[device.Id]=device.TotalBatches;
    }

    private void UpdateDawnAudio(double seconds)
    {
        // Menus which pause the simulation still allow their crafting/research cues.
        // Explicit pause, focus loss and observation breakpoints silence the session.
        if(!GameStates.GameOnFocus||_overlay=="pause"||_qaPaused){_audio.Pause();return;}
        _audio.Resume();_audio.Update(seconds);
    }

    private void UpdateProductionAudio()
    {
        foreach(var device in _sim.State.Devices.Values)
        {
            if(_audioObservedBatches.TryGetValue(device.Id,out long previous)&&device.TotalBatches>previous&&Distance(device.X,device.Y,Position)<8)
                _audio.Play(DawnAudioCue.Device);
            _audioObservedBatches[device.Id]=device.TotalBatches;
        }
        if(_audioObservedBatches.Count>_sim.State.Devices.Count)
            foreach(string id in _audioObservedBatches.Keys.Where(id=>!_sim.State.Devices.ContainsKey(id)).ToArray())_audioObservedBatches.Remove(id);
    }
}
