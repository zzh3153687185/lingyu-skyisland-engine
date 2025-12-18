using AuraEngine.Framework;
using AuraEngine.Sandbox;
using AuraEngine.Sandbox.Slots;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;

namespace AuraEngine.Test;

[TestClass]
public sealed class SlotTest
{
    public class ItemA() : ItemTemplate(new ItemPropertyTag() { State = ItemState.Solid })
    { }
    public class ItemB() : ItemTemplate(new ItemPropertyTag() { State = ItemState.Solid })
    { }

    /// <summary>
    /// This method must be called if you are testing logics about rendering. 
    /// </summary>
    private static void InitializeGraphics()
    {
        Game game = new AuraEngineGame();
        // use reflect to call game.DoInitialize() 
        MethodInfo? initMethod = game.GetType().GetMethod("DoInitialize", BindingFlags.NonPublic | BindingFlags.Instance);
        initMethod?.Invoke(game, null);
        GameStates.Initialize(game, new MonogameSettings());
    }
    [TestMethod]
    public void Test()
    {
        InitializeGraphics();
        World world = new World(new WorldSettings() { DirectoryName = "test", Seeds = new() { ChunkSeed = 0 } });
        SolidItemContainer container = new(world, "a", 100, 256);
        container.Initialize();
        var idt = world.WorldTable;
        ItemA itemA = new ItemA();
        container.Insert(0, new(itemA.GetId(idt), 10, itemA.DefaultTag));
        container.Insert(0, new(itemA.GetId(idt), 20, itemA.DefaultTag));
        ItemB itemB = new ItemB();
        container.Insert(0, new(itemB.GetId(idt), 100, itemA.DefaultTag));
        container.Insert(0, new(itemA.GetId(idt), 400, itemA.DefaultTag));

        container.FlushToProfile(true);
        
        ItemRegistery reg1 = container.Fetch(0, capacity: 1);
        ItemRegistery reg2 = container.Fetch(0, capacity: 100);
        ItemRegistery reg3 = container.Fetch(0, capacity: 1000);
        ItemRegistery reg4 = container.Fetch(0, capacity: 1000);
        ItemRegistery reg5 = container.Fetch(0, capacity: 1000);

        Console.WriteLine(reg1);
        Console.WriteLine(reg2);
        Console.WriteLine(reg3);
        Console.WriteLine(reg4);
        Console.WriteLine(reg5);

        SolidItemContainer sameContainer = new(world, "a", 100, 256);
        sameContainer.Initialize();

        ItemRegistery reg6 = sameContainer.Fetch(0, capacity: 1);
        ItemRegistery reg7 = sameContainer.Fetch(0, capacity: 100);
        ItemRegistery reg8 = sameContainer.Fetch(0, capacity: 1000);
        ItemRegistery reg9 = sameContainer.Fetch(0, capacity: 1000);
        ItemRegistery reg10 = sameContainer.Fetch(0, capacity: 1000);

        Console.WriteLine(reg6);
        Console.WriteLine(reg7);
        Console.WriteLine(reg8);
        Console.WriteLine(reg9);
        Console.WriteLine(reg10);

        sameContainer.Dispose();
    }
}
