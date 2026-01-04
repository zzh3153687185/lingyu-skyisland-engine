using System;
using System.Runtime.CompilerServices;

namespace AuraEngine.Sandbox;

public interface IOfflineRenderQueue
{
    /// <summary>
    /// Call a method to insert a new offline render task into the queue.  
    /// 
    /// </summary>
    /// <param name="task"></param> 
    void InsertTask(OfflineRenderTask task);

    /// <summary>
    /// Call a method to insert a new offline render task into the queue. The task will not be repeated if an identical task already exists in the queue.
    /// 
    /// </summary>
    /// <param name="taskFactory"></param>
    /// <param name="lineNumber"></param>
    /// <param name="filePath"></param>
    void InsertTaskNoRepeat(OfflineRenderTask task,
        [CallerLineNumber] int lineNumber = 0,
        [CallerFilePath] string filePath = ""
    );
}
