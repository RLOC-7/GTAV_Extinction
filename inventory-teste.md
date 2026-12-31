GTA5 Advanced Inventory — versão 1.0

Projeto Single Player SHVDN3 CEF / Chromium

Vamos estruturar o projeto como um mod independente para GTA V Story Mode, utilizando C# para a lógica do jogo e HTML/CSS/JavaScript para a interface.

Objetivo: criar um inventário de sobrevivência com coleta de objetos, gerenciamento de peso, equipamentos, alimentação, bebidas e armazenamento persistente.

Uma observação técnica: CEF não é fornecido pelo ScriptHookVDotNet. Portanto, usaremos CefSharp, que incorpora Chromium em uma janela C# sobreposta ao GTA V. Isso permite manter a interface em HTML sem depender do NUI do FiveM.

1. Tecnologias

Componente | Tecnologia
Mod principal | ScriptHookVDotNet 3
Linguagem | C#
Framework | .NET Framework 4.8
Interface | HTML5, CSS3, JavaScript
Navegador | CefSharp
Dados | JSON
Comunicação | CefSharp JavaScript Binding
Salvamento | Arquivo local

2. Estrutura completa

text

GTA5_AdvancedInventory/
│
├── GTA5_AdvancedInventory.csproj
│
├── Main.cs
├── Config.cs
│
├── Core/
│   ├── InventoryManager.cs
│   ├── WeightManager.cs
│   └── SaveManager.cs
│
├── Models/
│   ├── ItemDefinition.cs
│   ├── InventoryItem.cs
│   └── InventoryData.cs
│
├── Systems/
│   ├── PlayerNeeds.cs
│   ├── WeaponManager.cs
│   ├── HotbarManager.cs
│   └── LootManager.cs
│
├── UI/
│   ├── BrowserHost.cs
│   └── BrowserBridge.cs
│
├── Data/
│   ├── items.json
│   └── inventory.json
│
└── Web/
    ├── index.html
    ├── style.css
    └── app.js

3. Configuração do projeto

Crie o arquivo GTA5_AdvancedInventory.csproj:

xml

<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <TargetFramework>net48</TargetFramework>
    <PlatformTarget>x64</PlatformTarget>
    <LangVersion>7.3</LangVersion>
    <OutputType>Library</OutputType>
    <AssemblyName>GTA5_AdvancedInventory</AssemblyName>
    <RootNamespace>GTA5_AdvancedInventory</RootNamespace>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="CefSharp.WinForms"
                      Version="120.2.70" />
    <PackageReference Include="Newtonsoft.Json"
                      Version="13.0.3" />
  </ItemGroup>

  <ItemGroup>
    <Reference Include="ScriptHookVDotNet3">
      <HintPath>$(GTA_DIR)\ScriptHookVDotNet3.dll</HintPath>
      <Private>false</Private>
    </Reference>
  </ItemGroup>

  <ItemGroup>
    <None Include="Web\**\*"
          CopyToOutputDirectory="PreserveNewest" />
    <None Include="Data\**\*"
          CopyToOutputDirectory="PreserveNewest" />
  </ItemGroup>

</Project>

O GTA_DIR deverá apontar para a pasta de instalação do GTA V. A versão do CefSharp deve ser mantida compatível com o runtime do projeto e distribuída com suas dependências nativas x64.

4. Configuração geral

Config.cs

csharp

namespace GTA5_AdvancedInventory
{
    public static class Config
    {
        public const float MaxWeight = 50.0f;

        public const int InventorySlots = 30;

        public const int HotbarSlots = 5;

        public const float LootDistance = 2.5f;

        public const float InteractionDistance = 3.0f;

        public const int AutoSaveInterval = 60000;

        public const string OpenKey = "I";

        public const string LootKey = "E";

        public const string DataFolder =
            "GTA5_AdvancedInventory";
    }
}

5. Modelos de dados

Models/ItemDefinition.cs

csharp

namespace GTA5_AdvancedInventory.Models
{
    public class ItemDefinition
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Category { get; set; }
        public string Description { get; set; }
        public float Weight { get; set; }
        public bool Usable { get; set; }
        public bool Stackable { get; set; }
        public int MaxStack { get; set; }
        public string Icon { get; set; }
        public string WeaponHash { get; set; }
        public string Effect { get; set; }
    }
}

Models/InventoryItem.cs

csharp

namespace GTA5_AdvancedInventory.Models
{
    public class InventoryItem
    {
        public string Id { get; set; }
        public int Amount { get; set; }

        public InventoryItem()
        {
        }

        public InventoryItem(string id, int amount)
        {
            Id = id;
            Amount = amount;
        }
    }
}

Models/InventoryData.cs

csharp

using System.Collections.Generic;

namespace GTA5_AdvancedInventory.Models
{
    public class InventoryData
    {
        public List<InventoryItem> Items { get; set; }
            = new List<InventoryItem>();

        public Dictionary<int, string> Hotbar { get; set; }
            = new Dictionary<int, string>();

        public float Hunger { get; set; } = 100;
        public float Thirst { get; set; } = 100;
    }
}

6. Gerenciador de peso

Core/WeightManager.cs

csharp

using System.Collections.Generic;
using System.Linq;
using GTA5_AdvancedInventory.Models;

namespace GTA5_AdvancedInventory.Core
{
    public static class WeightManager
    {
        public static float Calculate(
            IEnumerable<InventoryItem> inventory,
            Dictionary<string, ItemDefinition> definitions)
        {
            return inventory.Sum(item =>
            {
                ItemDefinition definition;

                if (!definitions.TryGetValue(
                    item.Id, out definition))
                    return 0f;

                return definition.Weight * item.Amount;
            });
        }

        public static bool CanCarry(
            float currentWeight,
            float itemWeight,
            int amount)
        {
            return currentWeight +
                (itemWeight * amount) <= Config.MaxWeight;
        }
    }
}

7. Sistema principal do inventário

Core/InventoryManager.cs

csharp

using System.Collections.Generic;
using System.Linq;
using GTA5_AdvancedInventory.Models;

namespace GTA5_AdvancedInventory.Core
{
    public class InventoryManager
    {
        public InventoryData Data { get; private set; }

        public Dictionary<string, ItemDefinition> Definitions
            { get; private set; }

        public InventoryManager(
            Dictionary<string, ItemDefinition> definitions)
        {
            Definitions = definitions;
            Data = new InventoryData();
        }

        public float CurrentWeight
        {
            get
            {
                return WeightManager.Calculate(
                    Data.Items, Definitions);
            }
        }

        public bool AddItem(string id, int amount)
        {
            ItemDefinition definition;

            if (amount <= 0 ||
                !Definitions.TryGetValue(id, out definition))
                return false;

            if (!WeightManager.CanCarry(
                CurrentWeight, definition.Weight, amount))
                return false;

            var existing = Data.Items.FirstOrDefault(
                x => x.Id == id);

            if (existing != null)
            {
                if (!definition.Stackable ||
                    existing.Amount + amount > definition.MaxStack)
                    return false;

                existing.Amount += amount;
            }
            else
            {
                if (Data.Items.Count >= Config.InventorySlots)
                    return false;

                if (!definition.Stackable && amount > 1)
                    return false;

                if (amount > definition.MaxStack)
                    return false;

                Data.Items.Add(new InventoryItem(id, amount));
            }

            return true;
        }

        public bool RemoveItem(string id, int amount)
        {
            if (amount <= 0)
                return false;

            var item = Data.Items.FirstOrDefault(
                x => x.Id == id);

            if (item == null || item.Amount < amount)
                return false;

            item.Amount -= amount;

            if (item.Amount <= 0)
                Data.Items.Remove(item);

            return true;
        }

        public bool HasItem(string id, int amount = 1)
        {
            var item = Data.Items.FirstOrDefault(
                x => x.Id == id);

            return item != null && item.Amount >= amount;
        }

        public bool MoveItem(string id, int amount)
        {
            return HasItem(id, amount);
        }
    }
}

8. Salvamento automático

Core/SaveManager.cs

csharp

using System;
using System.IO;
using Newtonsoft.Json;
using GTA5_AdvancedInventory.Models;

namespace GTA5_AdvancedInventory.Core
{
    public static class SaveManager
    {
        private static string Folder
        {
            get
            {
                return Path.Combine(
                    AppDomain.CurrentDomain.BaseDirectory,
                    Config.DataFolder);
            }
        }

        private static string FilePath
        {
            get
            {
                return Path.Combine(Folder, "inventory.json");
            }
        }

        public static void Save(InventoryData data)
        {
            Directory.CreateDirectory(Folder);

            string json = JsonConvert.SerializeObject(
                data, Formatting.Indented);

            string temporary = FilePath + ".tmp";

            File.WriteAllText(temporary, json);

            if (File.Exists(FilePath))
            {
                string backup = FilePath + ".bak";

                File.Replace(temporary, FilePath, backup);
            }
            else
            {
                File.Move(temporary, FilePath);
            }
        }

        public static InventoryData Load()
        {
            if (!File.Exists(FilePath))
                return new InventoryData();

            try
            {
                string json = File.ReadAllText(FilePath);

                return JsonConvert.DeserializeObject<InventoryData>(
                    json) ?? new InventoryData();
            }
            catch
            {
                return new InventoryData();
            }
        }
    }
}

O arquivo de backup permite recuperar uma versão anterior caso o salvamento seja interrompido.

9. Sistema de alimentação e hidratação

Systems/PlayerNeeds.cs

csharp

using GTA5_AdvancedInventory.Models;

namespace GTA5_AdvancedInventory.Systems
{
    public class PlayerNeeds
    {
        private readonly InventoryData data;

        public PlayerNeeds(InventoryData inventory)
        {
            data = inventory;
        }

        public void Eat()
        {
            data.Hunger = Clamp(data.Hunger + 30);
        }

        public void Drink()
        {
            data.Thirst = Clamp(data.Thirst + 35);
        }

        public void Update(float elapsedSeconds)
        {
            data.Hunger = Clamp(
                data.Hunger - elapsedSeconds * 0.015f);

            data.Thirst = Clamp(
                data.Thirst - elapsedSeconds * 0.025f);
        }

        private float Clamp(float value)
        {
            return System.Math.Max(
                0, System.Math.Min(100, value));
        }
    }
}

Esses indicadores são um sistema de sobrevivência próprio do mod. Não alteram automaticamente a fome ou sede de outros mods.

10. Sistema de armas

Systems/WeaponManager.cs

csharp

using GTA;
using GTA.Native;
using GTA5_AdvancedInventory.Models;

namespace GTA5_AdvancedInventory.Systems
{
    public static class WeaponManager
    {
        public static bool GiveWeapon(
            Ped player,
            ItemDefinition definition,
            int ammunition)
        {
            if (player == null ||
                !player.Exists() ||
                string.IsNullOrEmpty(definition.WeaponHash))
                return false;

            int hash = Game.GenerateHash(
                definition.WeaponHash);

            Function.Call(
                Hash.GIVE_WEAPON_TO_PED,
                player.Handle,
                hash,
                ammunition,
                false,
                true
            );

            return true;
        }

        public static bool RemoveWeapon(
            Ped player,
            string weaponName)
        {
            if (player == null || !player.Exists())
                return false;

            int hash = Game.GenerateHash(weaponName);

            Function.Call(
                Hash.REMOVE_WEAPON_FROM_PED,
                player.Handle,
                hash
            );

            return true;
        }
    }
}

O inventário registra os equipamentos, enquanto as chamadas nativas do GTA fazem a integração com o personagem. Para evitar duplicações, a versão final deve sincronizar as armas equipadas com o inventário e tratar munições separadamente.

11. Hotbar

Systems/HotbarManager.cs

csharp

using GTA5_AdvancedInventory.Core;
using GTA5_AdvancedInventory.Models;

namespace GTA5_AdvancedInventory.Systems
{
    public class HotbarManager
    {
        private readonly InventoryManager inventory;

        public HotbarManager(InventoryManager manager)
        {
            inventory = manager;
        }

        public bool Assign(int slot, string itemId)
        {
            if (slot < 1 || slot > Config.HotbarSlots)
                return false;

            if (!inventory.HasItem(itemId))
                return false;

            inventory.Data.Hotbar[slot] = itemId;

            return true;
        }

        public bool Remove(int slot)
        {
            return inventory.Data.Hotbar.Remove(slot);
        }

        public string GetItem(int slot)
        {
            string id;

            return inventory.Data.Hotbar.TryGetValue(
                slot, out id) ? id : null;
        }
    }
}

A hotbar terá cinco posições configuráveis e poderá ser utilizada pelos atalhos numéricos.

12. Sistema de loot

Systems/LootManager.cs

Este módulo cria oportunidades de coleta em personagens e veículos próximos. A coleta deve ser acionada pelo jogador, em vez de retirar itens automaticamente de todos os personagens.

csharp

using System.Collections.Generic;
using System.Linq;
using GTA;
using GTA5_AdvancedInventory.Core;

namespace GTA5_AdvancedInventory.Systems
{
    public class LootManager
    {
        private readonly InventoryManager inventory;

        private readonly HashSet<int> lootedPeds =
            new HashSet<int>();

        private readonly HashSet<int> lootedVehicles =
            new HashSet<int>();

        public LootManager(InventoryManager manager)
        {
            inventory = manager;
        }

        public Entity FindNearbyLoot()
        {
            Ped player = Game.Player.Character;

            Ped ped = World.GetAllPeds()
                .Where(x => x.Exists() &&
                    x.Handle != player.Handle &&
                    !x.IsAlive &&
                    !lootedPeds.Contains(x.Handle))
                .OrderBy(x => x.Position.DistanceTo(
                    player.Position))
                .FirstOrDefault(x =>
                    x.Position.DistanceTo(player.Position)
                    <= Config.LootDistance);

            if (ped != null)
                return ped;

            Vehicle vehicle = World.GetAllVehicles()
                .Where(x => x.Exists() &&
                    !lootedVehicles.Contains(x.Handle))
                .OrderBy(x => x.Position.DistanceTo(
                    player.Position))
                .FirstOrDefault(x =>
                    x.Position.DistanceTo(player.Position)
                    <= Config.LootDistance);

            return vehicle;
        }

        public bool Loot(Entity entity)
        {
            if (entity == null || !entity.Exists())
                return false;

            Ped player = Game.Player.Character;

            if (entity.Position.DistanceTo(player.Position)
                > Config.LootDistance)
                return false;

            if (entity is Ped)
            {
                Ped ped = (Ped)entity;

                if (ped.IsAlive ||
                    lootedPeds.Contains(ped.Handle))
                    return false;

                lootedPeds.Add(ped.Handle);

                return inventory.AddItem("cash", 10);
            }

            if (entity is Vehicle)
            {
                Vehicle vehicle = (Vehicle)entity;

                if (lootedVehicles.Contains(vehicle.Handle))
                    return false;

                lootedVehicles.Add(vehicle.Handle);

                return inventory.AddItem("scrap", 1);
            }

            return false;
        }
    }
}

Importante: esta é uma implementação inicial de coleta, com recompensas fixas. A versão de produção deverá guardar o conteúdo do loot antes de marcar o recipiente como saqueado, para não perder o conteúdo quando o inventário estiver cheio. Também deverá persistir os recipientes saqueados se a coleta precisar sobreviver ao reinício do jogo.

13. Banco de itens

Data/items.json

json

[
  {
    "Id": "water",
    "Name": "Água mineral",
    "Category": "Bebidas",
    "Description": "Recupera a hidratação.",
    "Weight": 0.5,
    "Usable": true,
    "Stackable": true,
    "MaxStack": 10,
    "Icon": "water",
    "Effect": "thirst"
  },
  {
    "Id": "food",
    "Name": "Lanche",
    "Category": "Alimentos",
    "Description": "Recupera a fome.",
    "Weight": 0.8,
    "Usable": true,
    "Stackable": true,
    "MaxStack": 10,
    "Icon": "food",
    "Effect": "hunger"
  },
  {
    "Id": "bandage",
    "Name": "Atadura",
    "Category": "Medicina",
    "Description": "Recupera parte da vida.",
    "Weight": 0.3,
    "Usable": true,
    "Stackable": true,
    "MaxStack": 5,
    "Icon": "medical",
    "Effect": "health"
  },
  {
    "Id": "pistol",
    "Name": "Pistola",
    "Category": "Armas",
    "Description": "Arma de porte.",
    "Weight": 1.5,
    "Usable": true,
    "Stackable": false,
    "MaxStack": 1,
    "Icon": "weapon",
    "WeaponHash": "WEAPON_PISTOL",
    "Effect": "weapon"
  },
  {
    "Id": "ammo",
    "Name": "Munição",
    "Category": "Munições",
    "Description": "Munição para armas compatíveis.",
    "Weight": 0.1,
    "Usable": false,
    "Stackable": true,
    "MaxStack": 100,
    "Icon": "ammo",
    "Effect": "ammunition"
  },
  {
    "Id": "cash",
    "Name": "Dinheiro encontrado",
    "Category": "Diversos",
    "Description": "Dinheiro coletado.",
    "Weight": 0,
    "Usable": false,
    "Stackable": true,
    "MaxStack": 999999,
    "Icon": "cash",
    "Effect": "none"
  },
  {
    "Id": "scrap",
    "Name": "Sucata",
    "Category": "Diversos",
    "Description": "Material encontrado em veículos.",
    "Weight": 1.2,
    "Usable": false,
    "Stackable": true,
    "MaxStack": 50,
    "Icon": "scrap",
    "Effect": "none"
  }
]

14. Ponte entre C# e JavaScript

UI/BrowserBridge.cs

Esta classe expõe operações do inventário para o navegador.

csharp

using System.Linq;
using Newtonsoft.Json;
using GTA;
using GTA.Native;
using GTA5_AdvancedInventory.Core;
using GTA5_AdvancedInventory.Models;
using GTA5_AdvancedInventory.Systems;

namespace GTA5_AdvancedInventory.UI
{
    public class BrowserBridge
    {
        private readonly InventoryManager inventory;
        private readonly PlayerNeeds needs;

        public BrowserBridge(
            InventoryManager manager,
            PlayerNeeds playerNeeds)
        {
            inventory = manager;
            needs = playerNeeds;
        }

        public string GetSnapshot()
        {
            return JsonConvert.SerializeObject(new
            {
                items = inventory.Data.Items.Select(item =>
                {
                    ItemDefinition definition;

                    inventory.Definitions.TryGetValue(
                        item.Id, out definition);

                    return new
                    {
                        id = item.Id,
                        amount = item.Amount,
                        name = definition?.Name ?? item.Id,
                        category = definition?.Category ?? "Diversos",
                        description = definition?.Description ?? "",
                        weight = definition?.Weight ?? 0,
                        icon = definition?.Icon ?? "box",
                        usable = definition?.Usable ?? false
                    };
                }),
                weight = inventory.CurrentWeight,
                maxWeight = Config.MaxWeight,
                hunger = inventory.Data.Hunger,
                thirst = inventory.Data.Thirst,
                hotbar = inventory.Data.Hotbar
            });
        }

        public bool UseItem(string id)
        {
            if (!inventory.HasItem(id))
                return false;

            ItemDefinition definition;

            if (!inventory.Definitions.TryGetValue(
                id, out definition) || !definition.Usable)
                return false;

            bool success = false;

            switch (definition.Effect)
            {
                case "hunger":
                    needs.Eat();
                    success = true;
                    break;

                case "thirst":
                    needs.Drink();
                    success = true;
                    break;

                case "health":
                    var ped = Game.Player.Character;

                    if (ped.Exists() && ped.Health < ped.MaxHealth)
                    {
                        Function.Call(
                            Hash.SET_ENTITY_HEALTH,
                            ped.Handle,
                            System.Math.Min(
                                ped.MaxHealth,
                                ped.Health + 35),
                            0
                        );

                        success = true;
                    }
                    break;

                case "weapon":
                    success = WeaponManager.GiveWeapon(
                        Game.Player.Character,
                        definition,
                        30);
                    break;
            }

            if (success)
            {
                inventory.RemoveItem(id, 1);
                SaveManager.Save(inventory.Data);
            }

            return success;
        }

        public bool DropItem(string id, int amount)
        {
            bool success = inventory.RemoveItem(id, amount);

            if (success)
                SaveManager.Save(inventory.Data);

            return success;
        }

        public bool AssignHotbar(int slot, string id)
        {
            var hotbar = new HotbarManager(inventory);

            bool result = hotbar.Assign(slot, id);

            if (result)
                SaveManager.Save(inventory.Data);

            return result;
        }

        public void Close()
        {
            BrowserHost.SetVisible(false);
        }
    }
}

UI/BrowserHost.cs

csharp

using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using CefSharp;
using CefSharp.WinForms;

namespace GTA5_AdvancedInventory.UI
{
    public class BrowserHost : Form
    {
        private static BrowserHost instance;
        private static Thread browserThread;

        private ChromiumWebBrowser browser;

        private BrowserHost()
        {
            Text = "GTA5 Advanced Inventory";
            Width = 1100;
            Height = 720;

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            TopMost = true;
            ShowInTaskbar = false;

            browser = new ChromiumWebBrowser(
                new Uri(Path.Combine(
                    AppDomain.CurrentDomain.BaseDirectory,
                    "Web",
                    "index.html")).AbsoluteUri);

            browser.Dock = DockStyle.Fill;

            Controls.Add(browser);
        }

        public static void Start()
        {
            if (browserThread != null)
                return;

            browserThread = new Thread(() =>
            {
                var settings = new CefSettings();

                settings.CachePath = Path.Combine(
                    AppDomain.CurrentDomain.BaseDirectory,
                    "cef_cache");

                Cef.Initialize(settings);

                instance = new BrowserHost();

                Application.Run(instance);
            });

            browserThread.SetApartmentState(ApartmentState.STA);
            browserThread.IsBackground = true;
            browserThread.Start();
        }

        public static void RegisterBridge(BrowserBridge bridge)
        {
            if (instance == null || instance.IsDisposed)
                return;

            instance.Invoke(new Action(() =>
            {
                instance.browser.JavascriptObjectRepository
                    .Register(
                        "inventory",
                        bridge,
                        isAsync: true,
                        options: BindingOptions.DefaultBinder
                    );
            }));
        }

        public static void SetVisible(bool visible)
        {
            if (instance == null || instance.IsDisposed)
                return;

            instance.BeginInvoke(new Action(() =>
            {
                if (visible)
                {
                    instance.Show();
                    instance.Activate();
                }
                else
                {
                    instance.Hide();
                }
            }));
        }

        protected override void OnFormClosing(
            FormClosingEventArgs e)
        {
            e.Cancel = true;
            Hide();
        }
    }
}

Nota de integração: o exemplo usa uma janela WinForms sobreposta, não um overlay transparente de renderização dentro do DirectX. O posicionamento e o foco da janela devem ser ajustados à resolução e ao modo de exibição do GTA V. O binding JavaScript deve ser registrado antes de chamar CefSharp.BindObjectAsync.

15. Inicialização do mod

Main.cs

csharp

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using GTA;
using GTA.Native;
using GTA5_AdvancedInventory.Core;
using GTA5_AdvancedInventory.Models;
using GTA5_AdvancedInventory.Systems;
using GTA5_AdvancedInventory.UI;
using Newtonsoft.Json;

namespace GTA5_AdvancedInventory
{
    public class Main : Script
    {
        private InventoryManager inventory;
        private PlayerNeeds needs;
        private LootManager loot;
        private HotbarManager hotbar;

        private Entity nearbyLoot;

        private bool opened;
        private DateTime lastSave = DateTime.Now;
        private DateTime lastNeedsUpdate = DateTime.Now;

        public Main()
        {
            string path = Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                "Data",
                "items.json");

            var definitions =
                JsonConvert.DeserializeObject<List<ItemDefinition>>(
                    File.ReadAllText(path));

            var dictionary = definitions.ToDictionary(
                x => x.Id,
                x => x);

            inventory = new InventoryManager(dictionary);

            inventory.Data = SaveManager.Load();

            needs = new PlayerNeeds(inventory.Data);
            loot = new LootManager(inventory);
            hotbar = new HotbarManager(inventory);

            BrowserHost.Start();

            Tick += OnTick;
            KeyDown += OnKeyDown;
            Aborted += OnAborted;

            Interval = 100;

            UIReady();
        }

        private void UIReady()
        {
            var bridge = new BrowserBridge(inventory, needs);

            GameFiber.StartNew(() =>
            {
                while (true)
                {
                    try
                    {
                        BrowserHost.RegisterBridge(bridge);
                        break;
                    }
                    catch
                    {
                        Script.Wait(500);
                    }

                    Script.Wait(500);
                }
            });
        }

        private void OnKeyDown(
            object sender,
            KeyEventArgs e)
        {
            if (e.KeyCode == Keys.I)
            {
                opened = !opened;
                BrowserHost.SetVisible(opened);
            }

            if (e.KeyCode == Keys.E && !opened)
            {
                if (nearbyLoot != null &&
                    nearbyLoot.Exists())
                {
                    loot.Loot(nearbyLoot);
                    SaveManager.Save(inventory.Data);
                }
            }

            if (opened)
                return;

            if (e.KeyCode >= Keys.D1 &&
                e.KeyCode <= Keys.D5)
            {
                int slot = e.KeyCode - Keys.D0;
                UseHotbar(slot);
            }
        }

        private void UseHotbar(int slot)
        {
            string id = hotbar.GetItem(slot);

            if (id == null)
                return;

            var bridge = new BrowserBridge(inventory, needs);

            bridge.UseItem(id);
        }

        private void OnTick(
            object sender,
            EventArgs e)
        {
            if (opened)
            {
                Function.Call(
                    Hash.DISABLE_ALL_CONTROL_ACTIONS,
                    0);
            }

            nearbyLoot = loot.FindNearbyLoot();

            DateTime now = DateTime.Now;

            float elapsed = (float)(
                now - lastNeedsUpdate).TotalSeconds;

            if (elapsed > 0)
            {
                needs.Update(elapsed);
                lastNeedsUpdate = now;
            }

            if ((now - lastSave).TotalMilliseconds >=
                Config.AutoSaveInterval)
            {
                SaveManager.Save(inventory.Data);
                lastSave = now;
            }
        }

        private void OnAborted(
            object sender,
            EventArgs e)
        {
            SaveManager.Save(inventory.Data);
            BrowserHost.SetVisible(false);
        }
    }
}

Para esse arquivo compilar, InventoryManager.Data precisa ter um setter acessível. Altere a propriedade na classe InventoryManager para:

csharp

public InventoryData Data { get; set; }

Há também um detalhe importante: o GameFiber não deve ser usado como mecanismo de espera pela janela CEF sem um limite de tentativas. Em uma compilação de produção, o registro da ponte deve ser acionado pelo evento de inicialização do navegador, evitando tentativas repetidas.

16. Interface HTML

Web/index.html

HTMLQuebrar linhasCopiar código

<!DOCTYPE html>
<html lang="pt-BR">
<head>
    <meta charset="UTF-8">
    <meta name="viewport" content="width=device-width, initial-scale=1">
    <title>Advanced Inventory</title>
    <link rel="stylesheet" href="style.css">
</head>

<body>

<div class="inventory">

    <header class="topbar">
        <div>
            <span class="subtitle">STORY MODE</span>
            <h1>INVENTORY</h1>
        </div>

        <button id="close">✕</button>
    </header>

    <section class="status">

        <div class="status-card">
            <span>CAPACIDADE</span>
            <h2 id="weight">0 / 50 KG</h2>
            <div class="progress">
                <div id="weightBar"></div>
            </div>
        </div>

        <div class="status-card">
            <span>FOME</span>
            <h2 id="hunger">100%</h2>
            <div class="progress">
                <div id="hungerBar"></div>
            </div>
        </div>

        <div class="status-card">
            <span>HIDRATAÇÃO</span>
            <h2 id="thirst">100%</h2>
            <div class="progress">
                <div id="thirstBar"></div>
            </div>
        </div>

    </section>

    <main class="content">

        <section class="inventory-panel">

            <div class="panel-header">
                <h2>MOCHILA</h2>
                <span id="itemCount">0 ITENS</span>
            </div>

            <nav class="categories">
                <button class="active" data-category="Todos">
                    Todos
                </button>
                <button data-category="Armas">Armas</button>
                <button data-category="Alimentos">Alimentos</button>
                <button data-category="Bebidas">Bebidas</button>
                <button data-category="Medicina">Medicina</button>
                <button data-category="Diversos">Diversos</button>
            </nav>

            <div id="items" class="items-grid"></div>

        </section>

        <aside class="details-panel">

            <h2>DETALHES DO ITEM</h2>

            <div id="selectedIcon" class="selected-icon">
                ?
            </div>

            <h3 id="selectedName">Selecione um item</h3>

            <p id="selectedDescription">
                Escolha um item para visualizar os detalhes.
            </p>

            <div class="detail-info">
                <span>PESO</span>
                <strong id="selectedWeight">--</strong>
            </div>

            <div class="detail-info">
                <span>QUANTIDADE</span>
                <strong id="selectedAmount">--</strong>
            </div>

            <button id="useItem" class="primary" disabled>
                UTILIZAR
            </button>

            <button id="dropItem" class="danger" disabled>
                DESCARTAR
            </button>

        </aside>

    </main>

    <section class="hotbar">

        <div class="hotbar-title">ATALHOS RÁPIDOS</div>

        <div class="hotbar-slots">

            <div class="hot-slot" data-slot="1">
                <span>1</span>
                <small>Arraste aqui</small>
            </div>

            <div class="hot-slot" data-slot="2">
                <span>2</span>
                <small>Arraste aqui</small>
            </div>

            <div class="hot-slot" data-slot="3">
                <span>3</span>
                <small>Arraste aqui</small>
            </div>

            <div class="hot-slot" data-slot="4">
                <span>4</span>
                <small>Arraste aqui</small>
            </div>

            <div class="hot-slot" data-slot="5">
                <span>5</span>
                <small>Arraste aqui</small>
            </div>

        </div>

    </section>

    <footer>
        <span>GTA5 ADVANCED INVENTORY</span>
        <span>PRESSIONE I PARA FECHAR</span>
    </footer>

</div>

<script src="app.js"></script>

</body>
</html>

17. Estilização CSS

Web/style.css

css

* {
    box-sizing: border-box;
    margin: 0;
    padding: 0;
}

body {
    font-family: Arial, sans-serif;
    background: #101318;
    color: #fff;
    overflow: hidden;
}

.inventory {
    width: 100%;
    height: 100vh;
    padding: 30px 45px;
    background:
        linear-gradient(135deg,
        rgba(15,19,25,.98),
        rgba(24,29,37,.97));
}

.topbar {
    display: flex;
    justify-content: space-between;
    align-items: center;
    border-bottom: 1px solid #343b45;
    padding-bottom: 20px;
}

.subtitle {
    color: #9babbc;
    font-size: 11px;
    letter-spacing: 4px;
}

h1 {
    font-size: 30px;
    letter-spacing: 5px;
    margin-top: 5px;
}

button {
    border: none;
    cursor: pointer;
    color: white;
    font-weight: bold;
}

#close {
    width: 42px;
    height: 42px;
    background: #303844;
    border-radius: 5px;
    font-size: 18px;
}

.status {
    display: grid;
    grid-template-columns: repeat(3, 1fr);
    gap: 15px;
    margin: 22px 0;
}

.status-card {
    background: #202630;
    border: 1px solid #303945;
    padding: 15px;
    border-radius: 5px;
}

.status-card span {
    font-size: 11px;
    color: #aab5c2;
}

.status-card h2 {
    margin: 10px 0;
    font-size: 18px;
}

.progress {
    height: 5px;
    background: #424b58;
    border-radius: 10px;
    overflow: hidden;
}

.progress div {
    height: 100%;
    width: 100%;
    background: #d3a34f;
    transition: width .2s;
}

.content {
    display: grid;
    grid-template-columns: 1fr 280px;
    gap: 20px;
    height: 390px;
}

.inventory-panel,
.details-panel {
    background: #202630;
    border: 1px solid #343d49;
    border-radius: 6px;
    padding: 20px;
}

.panel-header {
    display: flex;
    justify-content: space-between;
    align-items: center;
}

.panel-header h2,
.details-panel h2 {
    font-size: 15px;
    letter-spacing: 2px;
}

.panel-header span {
    color: #aeb9c5;
    font-size: 11px;
}

.categories {
    display: flex;
    flex-wrap: wrap;
    gap: 6px;
    margin: 18px 0;
}

.categories button {
    background: #303945;
    padding: 9px 12px;
    border-radius: 3px;
    font-size: 11px;
}

.categories button.active,
.categories button:hover {
    background: #bd8e42;
}

.items-grid {
    display: grid;
    grid-template-columns: repeat(5, 1fr);
    gap: 9px;
    overflow-y: auto;
    max-height: 270px;
}

.item {
    height: 105px;
    background: #2a333f;
    border: 1px solid #424d5b;
    border-radius: 5px;
    padding: 10px;
    cursor: grab;
    position: relative;
}

.item.selected {
    border: 2px solid #d3a34f;
}

.item .icon {
    font-size: 26px;
    margin-bottom: 10px;
}

.item .name {
    font-size: 10px;
    color: #dce2e9;
}

.item .amount {
    position: absolute;
    right: 8px;
    top: 8px;
    font-size: 11px;
    color: #e5bb72;
}

.details-panel {
    text-align: center;
}

.selected-icon {
    font-size: 45px;
    margin: 30px 0 15px;
}

.details-panel h3 {
    margin-bottom: 10px;
}

.details-panel p {
    color: #9daab8;
    font-size: 12px;
    line-height: 1.5;
    min-height: 40px;
}

.detail-info {
    display: flex;
    justify-content: space-between;
    padding: 12px 0;
    border-bottom: 1px solid #3a434f;
    font-size: 12px;
}

.primary,
.danger {
    width: 100%;
    padding: 12px;
    margin-top: 12px;
    border-radius: 4px;
}

.primary {
    background: #b98a42;
}

.danger {
    background: #873c3c;
}

button:disabled {
    opacity: .35;
    cursor: not-allowed;
}

.hotbar {
    margin-top: 20px;
}

.hotbar-title {
    font-size: 11px;
    color: #aeb9c5;
    margin-bottom: 10px;
    letter-spacing: 2px;
}

.hotbar-slots {
    display: flex;
    gap: 12px;
}

.hot-slot {
    width: 90px;
    height: 70px;
    border: 1px dashed #657080;
    background: #252e39;
    border-radius: 4px;
    padding: 8px;
    cursor: pointer;
}

.hot-slot span {
    color: #e5b768;
    font-weight: bold;
}

.hot-slot small {
    display: block;
    font-size: 9px;
    color: #aeb9c5;
    margin-top: 10px;
}

.hot-slot.over {
    border-color: #d3a34f;
    background: #394351;
}

footer {
    display: flex;
    justify-content: space-between;
    margin-top: 20px;
    font-size: 10px;
    color: #7e8997;
    letter-spacing: 2px;
}

18. JavaScript — lógica da interface

Web/app.js

javascript

let bridge = null;
let inventoryData = null;
let selectedItem = null;
let currentCategory = "Todos";

const icons = {
    water: "💧",
    food: "🍔",
    medical: "🩹",
    weapon: "🔫",
    ammo: "📦",
    cash: "💵",
    scrap: "⚙️",
    box: "📦"
};

async function initialize() {
    try {
        await CefSharp.BindObjectAsync("inventory");

        bridge = window.inventory;

        await refreshInventory();
    } catch (error) {
        console.error("Falha na comunicação:", error);
    }
}

async function refreshInventory() {
    if (!bridge) return;

    const raw = await bridge.GetSnapshot();

    inventoryData = JSON.parse(raw);

    renderInventory();
    updateStatus();
    updateHotbar();
}

function renderInventory() {
    const container = document.getElementById("items");

    container.innerHTML = "";

    const items = inventoryData.items.filter(item => {
        return currentCategory === "Todos" ||
               item.category === currentCategory;
    });

    document.getElementById("itemCount").textContent =
        items.length + " ITENS";

    items.forEach(item => {
        const element = document.createElement("div");

        element.className = "item";

        if (selectedItem && selectedItem.id === item.id) {
            element.classList.add("selected");
        }

        element.draggable = true;

        element.innerHTML = `
            <div class="icon">
                ${icons[item.icon] || "📦"}
            </div>
            <div class="name">${escapeHTML(item.name)}</div>
            <div class="amount">x${item.amount}</div>
        `;

        element.onclick = () => selectItem(item);

        element.addEventListener("dragstart", event => {
            event.dataTransfer.setData("itemId", item.id);
        });

        container.appendChild(element);
    });
}

function selectItem(item) {
    selectedItem = item;

    document.getElementById("selectedIcon").textContent =
        icons[item.icon] || "📦";

    document.getElementById("selectedName").textContent =
        item.name;

    document.getElementById("selectedDescription").textContent =
        item.description;

    document.getElementById("selectedWeight").textContent =
        item.weight + " KG";

    document.getElementById("selectedAmount").textContent =
        item.amount;

    document.getElementById("useItem").disabled =
        !item.usable;

    document.getElementById("dropItem").disabled = false;

    renderInventory();
}

function updateStatus() {
    const weight = inventoryData.weight;
    const max = inventoryData.maxWeight;

    document.getElementById("weight").textContent =
        weight.toFixed(1) + " / " + max + " KG";

    document.getElementById("weightBar").style.width =
        Math.min(100, weight / max * 100) + "%";

    document.getElementById("hunger").textContent =
        Math.round(inventoryData.hunger) + "%";

    document.getElementById("thirst").textContent =
        Math.round(inventoryData.thirst) + "%";

    document.getElementById("hungerBar").style.width =
        inventoryData.hunger + "%";

    document.getElementById("thirstBar").style.width =
        inventoryData.thirst + "%";
}

function updateHotbar() {
    document.querySelectorAll(".hot-slot").forEach(slot => {
        const id = inventoryData.hotbar[slot.dataset.slot];

        const item = inventoryData.items.find(
            x => x.id === id
        );

        slot.innerHTML = `
            <span>${slot.dataset.slot}</span>
            <small>${item ? escapeHTML(item.name) : "Arraste aqui"}</small>
        `;
    });
}

document.querySelectorAll(".categories button")
    .forEach(button => {
        button.addEventListener("click", () => {
            document.querySelectorAll(".categories button")
                .forEach(x => x.classList.remove("active"));

            button.classList.add("active");

            currentCategory = button.dataset.category;

            renderInventory();
        });
    });

document.getElementById("useItem").onclick = async () => {
    if (!selectedItem || !bridge) return;

    const result = await bridge.UseItem(selectedItem.id);

    if (result) {
        selectedItem = null;
        await refreshInventory();
    }
};

document.getElementById("dropItem").onclick = async () => {
    if (!selectedItem || !bridge) return;

    const result = await bridge.DropItem(
        selectedItem.id, 1
    );

    if (result) {
        selectedItem = null;
        await refreshInventory();
    }
};

document.querySelectorAll(".hot-slot").forEach(slot => {
    slot.addEventListener("dragover", event => {
        event.preventDefault();
        slot.classList.add("over");
    });

    slot.addEventListener("dragleave", () => {
        slot.classList.remove("over");
    });

    slot.addEventListener("drop", async event => {
        event.preventDefault();

        slot.classList.remove("over");

        const id = event.dataTransfer.getData("itemId");

        if (!id || !bridge) return;

        await bridge.AssignHotbar(
            Number(slot.dataset.slot), id
        );

        await refreshInventory();
    });
});

document.getElementById("close").onclick = async () => {
    if (bridge) await bridge.Close();
};

function escapeHTML(value) {
    return String(value).replace(/[&<>"']/g, char => ({
        "&": "&amp;",
        "<": "&lt;",
        ">": "&gt;",
        '"': "&quot;",
        "'": "&#39;"
    })[char]);
}

window.addEventListener("DOMContentLoaded", initialize);

Interface implementadaA interface agora contempla:

- Inventário em grade.
- Filtros por categoria.
- Seleção de itens.
- Detalhes e peso.
- Barra de fome e hidratação.
- Arrastar itens para os cinco atalhos.
- Utilização e descarte de objetos.

O arrastar e soltar implementado aqui associa objetos à hotbar. A reorganização livre entre posições da mochila ainda exigiria um modelo de slots persistentes.

19. Correção da inicialização do CEF

Para evitar uma condição de corrida entre a abertura do navegador e o registro da ponte JavaScript, recomendo substituir o método Start() de BrowserHost pela seguinte implementação.

Ela registra a ponte quando o Chromium informa que terminou de inicializar.

Adicione o campo:

csharp

private static BrowserBridge pendingBridge;

Substitua Start() por:

csharp

public static void Start(BrowserBridge bridge)
{
    if (browserThread != null)
        return;

    pendingBridge = bridge;

    browserThread = new Thread(() =>
    {
        var settings = new CefSettings();

        settings.CachePath = Path.Combine(
            AppDomain.CurrentDomain.BaseDirectory,
            "cef_cache");

        Cef.Initialize(settings);

        instance = new BrowserHost();

        instance.browser.IsBrowserInitializedChanged +=
            (sender, args) =>
            {
                if (args.IsBrowserInitialized)
                {
                    instance.browser.JavascriptObjectRepository
                        .Register(
                            "inventory",
                            pendingBridge,
                            isAsync: false,
                            options: BindingOptions.DefaultBinder);
                }
            };

        Application.Run(instance);
    });

    browserThread.SetApartmentState(ApartmentState.STA);
    browserThread.IsBackground = true;
    browserThread.Start();
}

No Main.cs, substitua:

csharp

BrowserHost.Start();

UIReady();

Por:

csharp

var bridge = new BrowserBridge(inventory, needs);

BrowserHost.Start(bridge);

Remova o método UIReady() anterior.

Isso elimina a necessidade de tentar registrar repetidamente a ponte enquanto o navegador ainda está inicializando.

20. Melhorias importantes para a próxima etapa

A implementação acima é uma base funcional de desenvolvimento, mas algumas funções precisam de integração adicional antes de serem consideradas prontas para uso prolongado:

Recurso | Estado
Cadastro de itens | Implementado
Cálculo de peso | Implementado
Salvamento JSON | Implementado
Alimentação e hidratação | Implementado
Cura | Implementada
Equipar pistola | Implementado
Hotbar | Implementada
Drag and drop para hotbar | Implementado
Loot de NPC morto | Protótipo
Loot de veículos | Protótipo
Transferência entre inventários | Pendente
Descarte físico no mundo | Pendente
Munição sincronizada | Pendente
Reorganização de slots | Pendente
Persistência de recipientes saqueados | Pendente

Há três cuidados particularmente importantes:

1. O loot precisa ser transacional: um recipiente só deve ser marcado como saqueado depois que seus objetos forem efetivamente transferidos.
2. A identificação de NPCs e veículos saqueados precisa ser persistente e não depender exclusivamente dos handles temporários do GTA.
3. O overlay precisa acompanhar a janela do jogo, inclusive quando o jogador altera a resolução ou utiliza outro modo de tela.

21. Instalação no GTA V

Instalação passo a passo

1. Instale o ScriptHookV
   Instale o ScriptHookV e o ScriptHookVDotNet 3 compatíveis com sua versão do GTA V.
2. Configure o Visual Studio
   Instale o Visual Studio com suporte a desenvolvimento desktop .NET e o targeting pack do .NET Framework 4.8.
3. Configure o projeto
   Aponte GTA_DIR para a pasta do GTA V e restaure os pacotes NuGet.
4. Compile em x64
   Gere a DLL Release e copie as dependências do CefSharp, incluindo os arquivos nativos, subprocesso e pasta de localidades.
5. Instale os arquivos
   Copie a DLL, os arquivos de dependência e as pastas Web e Data para a pasta scripts.
6. Execute o GTA V
   Entre no modo história e pressione I para abrir o inventário.

A instalação ficará semelhante a esta:

text

Grand Theft Auto V/
│
├── GTA5.exe
├── ScriptHookV.dll
├── ScriptHookVDotNet.asi
│
└── scripts/
    └── GTA5_AdvancedInventory/
        ├── GTA5_AdvancedInventory.dll
        ├── CefSharp.dll
        ├── CefSharp.Core.dll
        ├── CefSharp.WinForms.dll
        ├── CefSharp.BrowserSubprocess.exe
        ├── Newtonsoft.Json.dll
        │
        ├── locales/
        ├── Web/
        │   ├── index.html
        │   ├── style.css
        │   └── app.js
        │
        └── Data/
            ├── items.json
            └── inventory.json

Atenção: a localização final deve ser compatível com o caminho usado pelo código para localizar os arquivos. O projeto apresentado ainda precisa de ajustes de empacotamento e testes de integração no GTA V antes de ser considerado uma versão compilável e pronta para distribuição. A janela CEF também precisa de configuração de posicionamento e foco.

22. Resultado visual esperado

Grand Theft Auto VI - Roleplay :: Behance

[PAID] [QBCore | ESX] Advanced Inventory System - FiveM Releases - Cfx Forum

Dreadweave - Steam - GTAKU

O resultado pretendido é um inventário independente do FiveM, integrado ao GTA V Single Player, com interface moderna e gerenciamento de itens persistente.

23. Próxima versão recomendada

Minha recomendação é desenvolver a versão 1.1 com foco na integração real com o mundo do GTA V:

- Loot com conteúdo aleatório e individual para cada NPC.
- Porta-malas com armazenamento próprio para cada veículo.
- Mochila com slots e movimentação livre de objetos.
- Descarte de itens criando objetos físicos no chão.
- Sincronização de armas e munições com o arsenal do jogador.
- Animações de comer, beber e coletar objetos.
- Salvamento de todos os recipientes saqueados.
- Interface CEF com transparência e posicionamento dinâmico.

Importante: o código desta entrega é uma base de implementação, não um pacote .dll já compilado e testado. Não seria correto afirmar que todas as funcionalidades estão prontas sem executar os testes com o GTA V, SHVDN3 e as dependências do Chromium.