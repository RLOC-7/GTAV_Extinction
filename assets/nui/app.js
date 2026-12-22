/* GTA5 Extinction - Inventory NUI JavaScript */
(function() {
    'use strict';

    let bridge = null;
    let inventoryData = null;
    let selectedItem = null;
    let currentCategory = 'todos';

    const icons = {
        bandage: '🩹',
        antibiotic: '💊',
        cannedfood: '🥫',
        waterbottle: '💧',
        dirtywater: '💧',
        morphine: '💉',
        medkit: '🏥',
        vest: '🛡️',
        backpack: '🎒',
        'WEAPON_PISTOL': '🔫',
        'WEAPON_CARBINERIFLE': '🔫',
        ammo: '📦',
        scrap: '⚙️',
        box: '📦'
    };

    const categoryLabels = {
        todos: 'Todos',
        weapon: 'Armas',
        ammo: 'Munições',
        consumable: 'Consumíveis',
        equipment: 'Equipamento',
        material: 'Materiais'
    };

    function getIcon(itemId) {
        const id = itemId.toLowerCase();
        if (icons[id]) return icons[id];
        if (id.startsWith('weapon_')) return '🔫';
        if (id.startsWith('ammo:')) return '📦';
        if (id === 'vest') return '🛡️';
        if (id === 'backpack') return '🎒';
        return '📦';
    }

    async function initialize() {
        try {
            await CefSharp.BindObjectAsync('inventory');
            bridge = window.inventory;
            await refreshInventory();
        } catch (error) {
            console.error('Falha na comunicação com o NUI:', error);
            showToast('Falha na comunicação com o jogo', 'error');
        }
    }

    async function refreshInventory() {
        if (!bridge) return;

        try {
            const raw = await bridge.GetSnapshot();
            inventoryData = JSON.parse(raw);
            renderInventory();
            updateStatus();
            updateHotbar();
            updateEquipment();
        } catch (error) {
            console.error('Falha ao atualizar inventário:', error);
        }
    }

    function renderInventory() {
        const container = document.getElementById('items');
        container.innerHTML = '';

        const items = inventoryData.backpack.filter(item => {
            return currentCategory === 'todos' || item.type === currentCategory;
        });

        document.getElementById('itemCount').textContent = items.length + ' ITENS';

        items.forEach(item => {
            const element = document.createElement('div');
            element.className = 'item';
            if (selectedItem && selectedItem.id === item.id) {
                element.classList.add('selected');
            }
            element.draggable = true;

            element.innerHTML = `
                <div class="icon">${getIcon(item.id)}</div>
                <div class="name">${escapeHTML(item.name)}</div>
                <div class="amount">x${item.count}</div>
            `;

            element.onclick = () => selectItem(item);

            element.addEventListener('dragstart', event => {
                event.dataTransfer.setData('itemId', item.id);
            });

            container.appendChild(element);
        });
    }

    function selectItem(item) {
        selectedItem = item;

        document.getElementById('selectedIcon').textContent = getIcon(item.id);
        document.getElementById('selectedName').textContent = item.name;
        document.getElementById('selectedDescription').textContent = item.description || '';
        document.getElementById('selectedWeight').textContent = item.weight + ' KG';
        document.getElementById('selectedAmount').textContent = item.count;

        document.getElementById('btn-use').disabled = !item.isConsumable && !item.isWeapon;
        document.getElementById('btn-drop').disabled = false;

        renderInventory();
    }

    function updateStatus() {
        const weight = inventoryData.weightKg;
        const max = inventoryData.capacityKg;

        document.getElementById('weight').textContent = weight.toFixed(1) + ' / ' + max.toFixed(1) + ' KG';
        document.getElementById('weightBar').style.width = Math.min(100, weight / max * 100) + '%';

        document.getElementById('hunger').textContent = Math.round(inventoryData.hunger) + '%';
        document.getElementById('thirst').textContent = Math.round(inventoryData.thirst) + '%';

        document.getElementById('hungerBar').style.width = inventoryData.hunger + '%';
        document.getElementById('thirstBar').style.width = inventoryData.thirst + '%';

        // Cor da barra de peso se sobrecarregado
        const weightBar = document.getElementById('weightBar');
        if (inventoryData.isOverEncumbered) {
            weightBar.style.background = '#873c3c';
        } else {
            weightBar.style.background = '#d3a34f';
        }
    }

    function updateHotbar() {
        document.querySelectorAll('.hot-slot').forEach(slot => {
            const id = inventoryData.hotbar[slot.dataset.slot];
            const item = inventoryData.backpack.find(x => x.id === id);

            slot.innerHTML = `
                <span>${slot.dataset.slot}</span>
                <small>${item ? escapeHTML(item.name) : 'Arraste aqui'}</small>
            `;
        });
    }

    function updateEquipment() {
        const equipment = document.getElementById('equipment');
        equipment.innerHTML = '';

        const slotLabels = ['Capacete', 'Colete', 'Arma 1', 'Arma 2', 'Pistola', 'Faca', 'Rádio', 'Mochila'];
        let equipped = 0;

        inventoryData.equipment.forEach((slot, index) => {
            const slotEl = document.createElement('div');
            slotEl.className = 'equip-slot ' + (slot.isEmpty ? 'empty' : '');

            if (!slot.isEmpty) {
                equipped++;
                slotEl.innerHTML = `
                    <div class="slot-label">${slotLabels[index]}</div>
                    <div class="slot-item">${getIcon(slot.itemId)}</div>
                    <div class="slot-item-name">${escapeHTML(itemName(slot.itemId))}</div>
                `;
                slotEl.onclick = () => unequipSlot(index);
            } else {
                slotEl.innerHTML = `
                    <div class="slot-label">${slotLabels[index]}</div>
                    <div class="slot-item">–</div>
                `;
                slotEl.onclick = () => equipFromInventory(slotLabels[index]);
            }

            equipment.appendChild(slotEl);
        });

        document.getElementById('equipCount').textContent = equipped + '/8';
    }

    function itemName(itemId) {
        if (!inventoryData) return itemId;
        const item = inventoryData.backpack.find(x => x.id === itemId);
        return item ? item.name : itemId;
    }

    document.querySelectorAll('.categories .cat-btn').forEach(button => {
        button.addEventListener('click', () => {
            document.querySelectorAll('.categories .cat-btn').forEach(x => x.classList.remove('active'));
            button.classList.add('active');
            currentCategory = button.dataset.category;
            renderInventory();
        });
    });

    document.getElementById('btn-use').onclick = async () => {
        if (!selectedItem || !bridge) return;

        const result = await bridge.UseItem(selectedItem.id);
        if (result) {
            selectedItem = null;
            await refreshInventory();
        }
    };

    document.getElementById('btn-drop').onclick = async () => {
        if (!selectedItem || !bridge) return;

        const result = await bridge.DropItem(selectedItem.id, 1);
        if (result) {
            selectedItem = null;
            await refreshInventory();
        }
    };

    document.querySelectorAll('.hot-slot').forEach(slot => {
        slot.addEventListener('dragover', event => {
            event.preventDefault();
            slot.classList.add('over');
        });

        slot.addEventListener('dragleave', () => {
            slot.classList.remove('over');
        });

        slot.addEventListener('drop', async event => {
            event.preventDefault();
            slot.classList.remove('over');

            const id = event.dataTransfer.getData('itemId');
            if (!id || !bridge) return;

            await bridge.AssignHotbar(Number(slot.dataset.slot), id);
            await refreshInventory();
        });
    });

    document.getElementById('btn-close').onclick = async () => {
        if (bridge) await bridge.Close();
    };

    window.addEventListener('DOMContentLoaded', initialize);

    function escapeHTML(value) {
        return String(value).replace(/[&<>"']/g, char => ({
            '&': '&amp;',
            '<': '&lt;',
            '>': '&gt;',
            '"': '&quot;',
            "'": '&#39;'
        })[char]);
    }

    function showToast(message, type = 'info') {
        const toast = document.createElement('div');
        toast.className = 'toast ' + type;
        toast.textContent = message;
        document.body.appendChild(toast);
        toast.style.display = 'block';
        setTimeout(() => {
            toast.style.display = 'none';
            document.body.removeChild(toast);
        }, 3000);
    }

    // Expor funções globais para teste no console
    window.extinctionInventory = {
        refresh: refreshInventory,
        open: () => bridge && bridge.Open(),
        close: () => bridge && bridge.Close()
    };

})();