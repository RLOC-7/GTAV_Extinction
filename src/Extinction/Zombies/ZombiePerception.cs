using Extinction.Core;

namespace Extinction.Zombies
{
    /// <summary>
    /// Tipo de estímulo de ruído ouvido pelo zumbi. Diferentes estímulos
    /// têm alcance de audição e prioridade diferentes.
    /// </summary>
    public enum ZombieNoiseType
    {
        None = 0,
        /// <summary>Passos, respiração, movimento silencioso (curto alcance).</summary>
        Footsteps = 1,
        /// <summary>Tiros, explosões (longo alcance).</summary>
        Gunshot = 2,
        /// <summary>Motor de veículo, buzina (médio-longo alcance).</summary>
        Vehicle = 3,
        /// <summary>Grito de zumbi screamer, pack howl (médio alcance).</summary>
        Scream = 4,
        /// <summary>Corpo caindo, vidro quebrando (curto-médio alcance).</summary>
        Impact = 5,
    }

    /// <summary>
    /// O que o zumbi "sente" sobre o mundo em uma única atualização. Produzido
    /// pelo game adapter (visão, audição, distância) e consumido pela AI pura,
    /// mantendo a state machine livre de qualquer tipo GTA.
    /// </summary>
    public sealed class ZombiePerception
    {
        /// <summary>True quando há um alvo válido (o player está vivo).</summary>
        public bool HasTarget;

        /// <summary>Posição atual do alvo.</summary>
        public WorldPosition TargetPosition;

        /// <summary>Distância do zumbi até o alvo.</summary>
        public float TargetDistance;

        /// <summary>True quando o alvo está dentro do alcance de visão e sem obstrução.</summary>
        public bool CanSeeTarget;

        /// <summary>True quando um ruído foi ouvido neste tick.</summary>
        public bool HeardNoise;

        /// <summary>Tipo do ruído ouvido (inválido quando <see cref="HeardNoise"/> é false).</summary>
        public ZombieNoiseType NoiseType;

        /// <summary>Volume/intensidade do ruído (0..1). Quanto maior, maior o alcance de audição.</summary>
        public float NoiseVolume;

        /// <summary>Posição do ruído ouvido, quando <see cref="HeardNoise"/> é true.</summary>
        public WorldPosition NoisePosition;

        /// <summary>True quando o alvo está se movendo silenciosamente (agachado, não correndo).</summary>
        public bool TargetSneaking;
    }
}
