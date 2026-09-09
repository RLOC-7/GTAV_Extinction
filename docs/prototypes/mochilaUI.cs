// PROTÓTIPO (não compila, referência visual apenas).
// Layout de referência para a identidade dos menus (0.7.3+): painel
// quase-preto translúcido + filete neon + título + barra de peso + grade.
// A implementação oficial vive em src/Extinction/UI (MenuTheme, MenuChrome,
// SlotGrid) sobre SHVDN nativo, sem a dependência NativeUI usada aqui.
// Original: mochilaUI.cs (raiz do repo).
using System;
using System.Drawing;
using System.Windows.Forms;
using GTA;
using NativeUI; // Alterado de LemonUI para NativeUI

public class InventarioMod : Script
{
    private bool menuAberto = false;
    
    // Elementos da HUD usando NativeUI (UIResRectangle e UIResText)
    private UIResRectangle fundoPreto;
    private UIResRectangle linhaVerdeTopo;
    private UIResText tituloInventario;
    private UIResText textoPeso;
    private UIResRectangle barraPesoFundo;
    private UIResRectangle barraPesoPreenchimento;

    // Estrutura do Grid de Slots
    private const int TOTAL_SLOTS = 15;
    private const int COLUNAS = 5;
    private UIResRectangle[] slots = new UIResRectangle[TOTAL_SLOTS];

    public InventarioMod()
    {
        InitUI();

        Tick += OnTick;
        KeyDown += OnKeyDown;
    }

    private void InitUI()
    {
        // No NativeUI usamos Size e Point normais da System.Drawing em vez de SizeF e PointF

        // 1. Fundo Preto Translúcido
        fundoPreto = new UIResRectangle(new Point(560, 300), new Size(800, 480))
        {
            Color = Color.FromArgb(240, 2, 2, 3)
        };

        // 2. Detalhe da Borda Superior Verde Neon
        linhaVerdeTopo = new UIResRectangle(new Point(560, 300), new Size(800, 5))
        {
            Color = Color.FromArgb(255, 0, 255, 102)
        };

        // 3. Título do Menu
        // Nota: O construtor do UIResText pede (texto, posição, escala, cor, fonte, alinhamento)
        tituloInventario = new UIResText("INVENTARIO_", new Point(585, 320), 0.65f)
        {
            Color = Color.FromArgb(255, 0, 255, 102),
            Font = GTA.UI.Font.ChaletLondon
        };

        // 4. Barra de Peso (Fundo e Preenchimento)
        textoPeso = new UIResText("PESO: 13.5 / 30.0 kg", new Point(1085, 315), 0.32f)
        {
            Color = Color.White,
            Alignment = GTA.UI.Alignment.Right
        };

        barraPesoFundo = new UIResRectangle(new Point(935, 340), new Size(150, 8))
        {
            Color = Color.FromArgb(255, 31, 40, 51)
        };

        barraPesoPreenchimento = new UIResRectangle(new Point(935, 340), new Size(67, 8))
        {
            Color = Color.FromArgb(255, 0, 255, 102)
        };

        // 5. Construção Automática da Grade (Grid de Slots 5x3)
        int slotTamanho = 136; 
        int espacamento = 15;
        int gridXInicial = 585;
        int gridYInicial = 380;

        for (int i = 0; i < TOTAL_SLOTS; i++)
        {
            int linha = i / COLUNAS;
            int coluna = i % COLUNAS;

            int posX = gridXInicial + (coluna * (slotTamanho + espacamento));
            int posY = gridYInicial + (linha * (slotTamanho + espacamento));

            slots[i] = new UIResRectangle(new Point(posX, posY), new Size(slotTamanho, slotTamanho))
            {
                Color = Color.FromArgb(100, 31, 40, 51)
            };
        }
    }

    private void OnTick(object sender, EventArgs e)
    {
        if (menuAberto)
        {
            // Trava controles do jogo para o inventário focar
            Game.DisableAllControlsThisFrame();
            Game.EnableControlThisFrame(GTA.Control.LookLeftRight);
            Game.EnableControlThisFrame(GTA.Control.LookUpDown);

            // Renderiza componentes principais
            fundoPreto.Draw();
            linhaVerdeTopo.Draw();
            tituloInventario.Draw();
            textoPeso.Draw();
            barraPesoFundo.Draw();
            barraPesoPreenchimento.Draw();

            // Renderiza todos os slots da grade
            foreach (var slot in slots)
            {
                slot.Draw();
            }
        }
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.I)
        {
            menuAberto = !menuAberto;
            Game.IsCursorVisible = menuAberto;
        }
    }
}
