import type { CardType } from '../types/game';

interface CardArtworkProps {
  type: CardType;
}

const INK = '#231710';

export function CardArtwork({ type }: CardArtworkProps) {
  switch (type) {
    case 'ExplodingKitten':
      return (
        <svg viewBox="0 0 120 110" className="ek-art-svg" aria-hidden="true">
          {/* Explosion burst */}
          <polygon
            points="60,4 72,24 96,12 88,36 114,42 94,58 112,80 86,78 90,104 64,90 46,106 42,82 14,88 28,64 6,48 30,38 22,14 48,26"
            fill="#facc15"
            stroke={INK}
            strokeWidth="3.5"
            strokeLinejoin="round"
          />
          <polygon
            points="60,16 69,32 86,24 80,42 98,48 84,60 95,74 76,72 78,90 62,80 48,92 46,74 28,78 36,60 22,50 38,42 32,26 50,34"
            fill="#f97316"
          />
          {/* Bomb body */}
          <circle cx="60" cy="68" r="24" fill="#27272a" stroke={INK} strokeWidth="3.5" />
          <path d="M52,44 L68,44 L66,38 L54,38 Z" fill="#52525b" stroke={INK} strokeWidth="2.5" />
          {/* Lit fuse */}
          <path d="M60,38 C62,26 74,24 80,18" fill="none" stroke="#fef08a" strokeWidth="4" strokeLinecap="round" />
          <circle cx="82" cy="16" r="5" fill="#fef08a" stroke="#ef4444" strokeWidth="2.5" />
          {/* Panicking cat face on bomb */}
          <polygon points="44,54 49,42 56,50" fill="#fb923c" stroke={INK} strokeWidth="2.5" strokeLinejoin="round" />
          <polygon points="76,54 71,42 64,50" fill="#fb923c" stroke={INK} strokeWidth="2.5" strokeLinejoin="round" />
          <circle cx="52" cy="64" r="5.5" fill="#fff" stroke={INK} strokeWidth="2" />
          <circle cx="68" cy="64" r="5.5" fill="#fff" stroke={INK} strokeWidth="2" />
          <circle cx="52" cy="64" r="2" fill={INK} />
          <circle cx="68" cy="64" r="2" fill={INK} />
          <ellipse cx="60" cy="76" rx="6" ry="7" fill="#ef4444" stroke={INK} strokeWidth="2.2" />
        </svg>
      );

    case 'Defuse':
      return (
        <svg viewBox="0 0 120 110" className="ek-art-svg" aria-hidden="true">
          {/* Calm cat body */}
          <ellipse cx="44" cy="76" rx="22" ry="22" fill="#fed7aa" stroke={INK} strokeWidth="3.2" />
          <polygon points="26,64 28,44 42,56" fill="#fed7aa" stroke={INK} strokeWidth="3" strokeLinejoin="round" />
          <polygon points="62,64 60,44 46,56" fill="#fed7aa" stroke={INK} strokeWidth="3" strokeLinejoin="round" />
          {/* Focused eyes */}
          <circle cx="37" cy="72" r="3" fill={INK} />
          <circle cx="51" cy="72" r="3" fill={INK} />
          <path d="M40,80 Q44,84 48,80" fill="none" stroke={INK} strokeWidth="2.5" strokeLinecap="round" />
          {/* Sweat drop */}
          <path d="M22,60 C18,67 26,67 22,60 Z" fill="#38bdf8" stroke={INK} strokeWidth="1.8" />
          {/* Wire & Scissors */}
          <path d="M58,76 C70,66 76,56 84,56" fill="none" stroke="#ef4444" strokeWidth="4" strokeLinecap="round" />
          <path d="M84,56 L96,74" fill="none" stroke="#ef4444" strokeWidth="4" strokeLinecap="round" />
          {/* Bomb on right */}
          <circle cx="94" cy="82" r="15" fill="#27272a" stroke={INK} strokeWidth="3" />
          <circle cx="89" cy="77" r="3.5" fill="#71717a" />
          {/* Scissors cutting wire */}
          <g transform="translate(68,28) rotate(18)">
            <line x1="6" y1="22" x2="26" y2="8" stroke="#e2e8f0" strokeWidth="4.5" strokeLinecap="round" />
            <line x1="6" y1="8" x2="26" y2="22" stroke="#cbd5e1" strokeWidth="4.5" strokeLinecap="round" />
            <circle cx="4" cy="7" r="6" fill="none" stroke="#facc15" strokeWidth="3.5" />
            <circle cx="4" cy="23" r="6" fill="none" stroke="#facc15" strokeWidth="3.5" />
            <circle cx="15" cy="15" r="2.2" fill={INK} />
          </g>
        </svg>
      );

    case 'Nope':
      return (
        <svg viewBox="0 0 120 110" className="ek-art-svg" aria-hidden="true">
          {/* Grumpy cat */}
          <ellipse cx="46" cy="74" rx="22" ry="23" fill="#ffffff" stroke={INK} strokeWidth="3.2" />
          <polygon points="28,60 30,40 43,53" fill="#ffffff" stroke={INK} strokeWidth="3" strokeLinejoin="round" />
          <polygon points="64,60 62,40 49,53" fill="#ffffff" stroke={INK} strokeWidth="3" strokeLinejoin="round" />
          {/* Angry eyebrows */}
          <line x1="34" y1="64" x2="43" y2="68" stroke={INK} strokeWidth="3" strokeLinecap="round" />
          <line x1="58" y1="64" x2="49" y2="68" stroke={INK} strokeWidth="3" strokeLinecap="round" />
          <circle cx="39" cy="72" r="2.6" fill={INK} />
          <circle cx="53" cy="72" r="2.6" fill={INK} />
          <path d="M41,82 Q46,77 51,82" fill="none" stroke={INK} strokeWidth="2.6" strokeLinecap="round" />
          {/* Big NOPE stop sign */}
          <line x1="88" y1="62" x2="88" y2="98" stroke="#fef3c7" strokeWidth="6" strokeLinecap="round" />
          <line x1="88" y1="62" x2="88" y2="98" stroke={INK} strokeWidth="2.5" strokeLinecap="round" />
          <polygon
            points="75,18 101,18 113,30 113,52 101,64 75,64 63,52 63,30"
            fill="#dc2626"
            stroke="#ffffff"
            strokeWidth="3.5"
          />
          <polygon
            points="75,18 101,18 113,30 113,52 101,64 75,64 63,52 63,30"
            fill="none"
            stroke={INK}
            strokeWidth="2.5"
          />
          <text
            x="88"
            y="47"
            textAnchor="middle"
            fill="#ffffff"
            fontSize="15"
            fontWeight="900"
            fontFamily="sans-serif"
          >
            NOPE!
          </text>
        </svg>
      );

    case 'Skip':
      return (
        <svg viewBox="0 0 120 110" className="ek-art-svg" aria-hidden="true">
          {/* Speed lines */}
          <line x1="10" y1="36" x2="42" y2="36" stroke="#ffffff" strokeWidth="4" strokeLinecap="round" />
          <line x1="6" y1="54" x2="34" y2="54" stroke="#ffffff" strokeWidth="4" strokeLinecap="round" />
          <line x1="14" y1="74" x2="40" y2="74" stroke="#bae6fd" strokeWidth="4" strokeLinecap="round" />
          {/* Dust cloud */}
          <circle cx="24" cy="86" r="10" fill="#ffffff" stroke={INK} strokeWidth="2.5" />
          <circle cx="36" cy="90" r="8" fill="#ffffff" stroke={INK} strokeWidth="2.5" />
          {/* Sprinting cheetah cat */}
          <ellipse cx="66" cy="64" rx="24" ry="15" fill="#fde047" stroke={INK} strokeWidth="3.2" transform="rotate(-12 66 64)" />
          {/* Cheetah spots */}
          <circle cx="56" cy="62" r="3" fill={INK} />
          <circle cx="66" cy="58" r="2.8" fill={INK} />
          <circle cx="62" cy="70" r="2.5" fill={INK} />
          {/* Cat head leaning forward */}
          <circle cx="92" cy="46" r="16" fill="#fde047" stroke={INK} strokeWidth="3.2" />
          <polygon points="80,36 82,22 92,31" fill="#fde047" stroke={INK} strokeWidth="2.8" strokeLinejoin="round" />
          <polygon points="94,31 104,22 104,37" fill="#fde047" stroke={INK} strokeWidth="2.8" strokeLinejoin="round" />
          {/* Cool sunglasses */}
          <rect x="83" y="42" width="10" height="6" rx="2" fill={INK} />
          <rect x="95" y="42" width="10" height="6" rx="2" fill={INK} />
          <line x1="93" y1="45" x2="95" y2="45" stroke={INK} strokeWidth="2.5" />
          {/* Running legs */}
          <path d="M52,74 L38,94" stroke="#fde047" strokeWidth="7" strokeLinecap="round" />
          <path d="M52,74 L38,94" stroke={INK} strokeWidth="3" strokeLinecap="round" />
          <path d="M80,74 L100,90" stroke="#fde047" strokeWidth="7" strokeLinecap="round" />
          <path d="M80,74 L100,90" stroke={INK} strokeWidth="3" strokeLinecap="round" />
        </svg>
      );

    case 'Attack':
      return (
        <svg viewBox="0 0 120 110" className="ek-art-svg" aria-hidden="true">
          {/* Claw slash streaks */}
          <path d="M16,22 L44,50" stroke="#fef08a" strokeWidth="5" strokeLinecap="round" />
          <path d="M26,16 L54,44" stroke="#fef08a" strokeWidth="5" strokeLinecap="round" />
          <path d="M98,18 L76,42" stroke="#fef08a" strokeWidth="5" strokeLinecap="round" />
          {/* Fierce cat head */}
          <circle cx="60" cy="60" r="26" fill="#fef3c7" stroke={INK} strokeWidth="3.5" />
          <polygon points="38,44 38,22 54,36" fill="#fef3c7" stroke={INK} strokeWidth="3.2" strokeLinejoin="round" />
          <polygon points="82,44 82,22 66,36" fill="#fef3c7" stroke={INK} strokeWidth="3.2" strokeLinejoin="round" />
          {/* Red ninja headband */}
          <path d="M35,50 Q60,44 85,50 L84,57 Q60,51 36,57 Z" fill="#dc2626" stroke={INK} strokeWidth="2.5" />
          <path d="M84,53 L106,46 L102,56 Z" fill="#dc2626" stroke={INK} strokeWidth="2.2" />
          {/* Fierce eyes & roar */}
          <line x1="45" y1="60" x2="55" y2="64" stroke={INK} strokeWidth="3" strokeLinecap="round" />
          <line x1="75" y1="60" x2="65" y2="64" stroke={INK} strokeWidth="3" strokeLinecap="round" />
          <circle cx="50" cy="67" r="2.6" fill={INK} />
          <circle cx="70" cy="67" r="2.6" fill={INK} />
          <ellipse cx="60" cy="76" rx="7" ry="5" fill="#dc2626" stroke={INK} strokeWidth="2.2" />
          {/* Boxing gloves */}
          <circle cx="28" cy="84" r="13" fill="#ef4444" stroke={INK} strokeWidth="3" />
          <circle cx="92" cy="84" r="13" fill="#ef4444" stroke={INK} strokeWidth="3" />
        </svg>
      );

    case 'Shuffle':
      return (
        <svg viewBox="0 0 120 110" className="ek-art-svg" aria-hidden="true">
          {/* Swirling cards arc */}
          <g transform="translate(22,22) rotate(-22)">
            <rect width="24" height="32" rx="4" fill="#ffffff" stroke={INK} strokeWidth="2.8" />
            <text x="12" y="21" textAnchor="middle" fontSize="14" fill="#ef4444">♥</text>
          </g>
          <g transform="translate(50,10) rotate(4)">
            <rect width="24" height="32" rx="4" fill="#fef08a" stroke={INK} strokeWidth="2.8" />
            <text x="12" y="21" textAnchor="middle" fontSize="14" fill={INK}>♠</text>
          </g>
          <g transform="translate(78,24) rotate(24)">
            <rect width="24" height="32" rx="4" fill="#bae6fd" stroke={INK} strokeWidth="2.8" />
            <text x="12" y="21" textAnchor="middle" fontSize="14" fill="#0284c7">♣</text>
          </g>
          {/* Swirl arrows */}
          <path d="M24,62 C36,48 84,48 96,62" fill="none" stroke="#fde68a" strokeWidth="3.5" strokeDasharray="6 4" strokeLinecap="round" />
          {/* Juggling cat */}
          <circle cx="60" cy="76" r="22" fill="#fed7aa" stroke={INK} strokeWidth="3.2" />
          <polygon points="42,64 44,48 56,57" fill="#fed7aa" stroke={INK} strokeWidth="2.8" strokeLinejoin="round" />
          <polygon points="78,64 76,48 64,57" fill="#fed7aa" stroke={INK} strokeWidth="2.8" strokeLinejoin="round" />
          <circle cx="52" cy="73" r="3" fill={INK} />
          <circle cx="68" cy="73" r="3" fill={INK} />
          <path d="M54,82 Q60,88 66,82" fill="none" stroke={INK} strokeWidth="2.5" strokeLinecap="round" />
        </svg>
      );

    case 'SeeTheFuture':
      return (
        <svg viewBox="0 0 120 110" className="ek-art-svg" aria-hidden="true">
          {/* Floating numbered mini-cards */}
          <rect x="84" y="34" width="16" height="22" rx="3" fill="#ffffff" stroke={INK} strokeWidth="2.2" transform="rotate(10 92 45)" />
          <text x="92" y="49" textAnchor="middle" fontSize="11" fontWeight="900" fill={INK}>1</text>
          <rect x="92" y="54" width="16" height="22" rx="3" fill="#fef08a" stroke={INK} strokeWidth="2.2" transform="rotate(-6 100 65)" />
          <text x="100" y="69" textAnchor="middle" fontSize="11" fontWeight="900" fill={INK}>2</text>
          <rect x="78" y="68" width="16" height="22" rx="3" fill="#bae6fd" stroke={INK} strokeWidth="2.2" transform="rotate(6 86 79)" />
          <text x="86" y="83" textAnchor="middle" fontSize="11" fontWeight="900" fill={INK}>3</text>
          {/* Wizard cat */}
          <circle cx="48" cy="68" r="21" fill="#334155" stroke={INK} strokeWidth="3.2" />
          {/* Wizard hat */}
          <polygon points="24,52 72,52 50,12" fill="#7c3aed" stroke={INK} strokeWidth="3" strokeLinejoin="round" />
          <ellipse cx="48" cy="52" rx="26" ry="6" fill="#6d28d9" stroke={INK} strokeWidth="2.8" />
          <polygon points="48,26 51,33 58,33 52,37 54,44 48,40 42,44 44,37 38,33 45,33" fill="#fde047" />
          {/* Glowing cat eyes */}
          <circle cx="41" cy="67" r="4" fill="#fde047" stroke={INK} strokeWidth="2" />
          <circle cx="55" cy="67" r="4" fill="#fde047" stroke={INK} strokeWidth="2" />
          <circle cx="41" cy="67" r="1.5" fill={INK} />
          <circle cx="55" cy="67" r="1.5" fill={INK} />
          {/* Crystal ball */}
          <circle cx="48" cy="92" r="13" fill="#a78bfa" stroke={INK} strokeWidth="2.8" />
          <circle cx="44" cy="88" r="3.5" fill="#ede9fe" />
        </svg>
      );

    case 'Favor':
      return (
        <svg viewBox="0 0 120 110" className="ek-art-svg" aria-hidden="true">
          {/* Floating hearts */}
          <text x="20" y="34" fontSize="18">💖</text>
          <text x="86" y="32" fontSize="16">✨</text>
          {/* Cute begging cat */}
          <circle cx="60" cy="56" r="26" fill="#ffffff" stroke={INK} strokeWidth="3.2" />
          <polygon points="38,40 38,18 54,32" fill="#ffffff" stroke={INK} strokeWidth="3" strokeLinejoin="round" />
          <polygon points="82,40 82,18 66,32" fill="#ffffff" stroke={INK} strokeWidth="3" strokeLinejoin="round" />
          <polygon points="42,36 42,24 51,33" fill="#fbcfe8" />
          <polygon points="78,36 78,24 69,33" fill="#fbcfe8" />
          {/* Giant sparkling puppy-eyes */}
          <circle cx="49" cy="55" r="7.5" fill={INK} />
          <circle cx="71" cy="55" r="7.5" fill={INK} />
          <circle cx="46" cy="52" r="2.8" fill="#ffffff" />
          <circle cx="68" cy="52" r="2.8" fill="#ffffff" />
          <circle cx="52" cy="58" r="1.4" fill="#ffffff" />
          <circle cx="74" cy="58" r="1.4" fill="#ffffff" />
          {/* Rosy cheeks & tiny mouth */}
          <ellipse cx="38" cy="63" rx="5" ry="3" fill="#f9a8d4" />
          <ellipse cx="82" cy="63" rx="5" ry="3" fill="#f9a8d4" />
          <path d="M55,66 Q60,71 65,66" fill="none" stroke={INK} strokeWidth="2.5" strokeLinecap="round" />
          {/* Clasped begging paws */}
          <ellipse cx="52" cy="88" rx="9" ry="12" fill="#ffffff" stroke={INK} strokeWidth="3" transform="rotate(-12 52 88)" />
          <ellipse cx="68" cy="88" rx="9" ry="12" fill="#ffffff" stroke={INK} strokeWidth="3" transform="rotate(12 68 88)" />
        </svg>
      );

    case 'TacoCat':
      return (
        <svg viewBox="0 0 120 110" className="ek-art-svg" aria-hidden="true">
          {/* Lettuce & tomato sticking out */}
          <circle cx="32" cy="62" r="11" fill="#4ade80" stroke={INK} strokeWidth="2.5" />
          <circle cx="88" cy="62" r="11" fill="#4ade80" stroke={INK} strokeWidth="2.5" />
          <circle cx="40" cy="56" r="7" fill="#ef4444" stroke={INK} strokeWidth="2.2" />
          <circle cx="80" cy="56" r="7" fill="#ef4444" stroke={INK} strokeWidth="2.2" />
          {/* Cat peeking from inside taco */}
          <circle cx="60" cy="52" r="21" fill="#ffffff" stroke={INK} strokeWidth="3.2" />
          <polygon points="43,40 44,22 55,34" fill="#ffffff" stroke={INK} strokeWidth="2.8" strokeLinejoin="round" />
          <polygon points="77,40 76,22 65,34" fill="#ffffff" stroke={INK} strokeWidth="2.8" strokeLinejoin="round" />
          <circle cx="53" cy="50" r="2.8" fill={INK} />
          <circle cx="67" cy="50" r="2.8" fill={INK} />
          <path d="M55,57 Q60,61 65,57" fill="none" stroke={INK} strokeWidth="2.4" strokeLinecap="round" />
          {/* Crunchy Taco Shell */}
          <path
            d="M16,84 C16,52 104,52 104,84 Z"
            fill="#facc15"
            stroke={INK}
            strokeWidth="3.5"
            strokeLinejoin="round"
          />
          <circle cx="38" cy="74" r="2.2" fill="#ca8a04" />
          <circle cx="58" cy="68" r="2.2" fill="#ca8a04" />
          <circle cx="76" cy="75" r="2.2" fill="#ca8a04" />
        </svg>
      );

    case 'BeardCat':
      return (
        <svg viewBox="0 0 120 110" className="ek-art-svg" aria-hidden="true">
          {/* Cat ears & upper head */}
          <polygon points="36,42 38,18 54,32" fill="#fdba74" stroke={INK} strokeWidth="3" strokeLinejoin="round" />
          <polygon points="84,42 82,18 66,32" fill="#fdba74" stroke={INK} strokeWidth="3" strokeLinejoin="round" />
          <circle cx="60" cy="48" r="24" fill="#fdba74" stroke={INK} strokeWidth="3.2" />
          {/* Stoic eyes */}
          <circle cx="51" cy="46" r="3" fill={INK} />
          <circle cx="69" cy="46" r="3" fill={INK} />
          <polygon points="57,52 63,52 60,56" fill="#ec4899" />
          {/* Giant majestic bushy beard */}
          <path
            d="M32,54 C22,74 34,98 60,102 C86,98 98,74 88,54 C78,60 70,58 60,58 C50,58 42,60 32,54 Z"
            fill="#78350f"
            stroke={INK}
            strokeWidth="3.5"
            strokeLinejoin="round"
          />
          <path d="M46,68 Q50,84 48,92" fill="none" stroke="#b45309" strokeWidth="3" strokeLinecap="round" />
          <path d="M60,68 Q62,86 60,96" fill="none" stroke="#b45309" strokeWidth="3" strokeLinecap="round" />
          <path d="M74,68 Q70,84 72,92" fill="none" stroke="#b45309" strokeWidth="3" strokeLinecap="round" />
        </svg>
      );

    case 'HairyPotatoCat':
      return (
        <svg viewBox="0 0 120 110" className="ek-art-svg" aria-hidden="true">
          {/* Spiky potato hairs */}
          <line x1="22" y1="54" x2="12" y2="48" stroke={INK} strokeWidth="3" strokeLinecap="round" />
          <line x1="20" y1="72" x2="10" y2="76" stroke={INK} strokeWidth="3" strokeLinecap="round" />
          <line x1="98" y1="54" x2="108" y2="48" stroke={INK} strokeWidth="3" strokeLinecap="round" />
          <line x1="98" y1="74" x2="108" y2="80" stroke={INK} strokeWidth="3" strokeLinecap="round" />
          <line x1="60" y1="22" x2="60" y2="12" stroke={INK} strokeWidth="3" strokeLinecap="round" />
          {/* Tiny cat ears */}
          <polygon points="38,34 42,18 52,30" fill="#a16207" stroke={INK} strokeWidth="3" strokeLinejoin="round" />
          <polygon points="82,34 78,18 68,30" fill="#a16207" stroke={INK} strokeWidth="3" strokeLinejoin="round" />
          {/* Lumpy potato body */}
          <path
            d="M30,42 C22,58 22,86 42,96 C62,104 88,96 94,76 C100,56 90,32 66,28 C46,24 36,30 30,42 Z"
            fill="#b45309"
            stroke={INK}
            strokeWidth="3.5"
          />
          {/* Potato dimples */}
          <circle cx="38" cy="78" r="3" fill="#78350f" />
          <circle cx="82" cy="76" r="3.5" fill="#78350f" />
          <circle cx="76" cy="44" r="2.5" fill="#78350f" />
          {/* Derpy cat face */}
          <circle cx="50" cy="56" r="3.5" fill={INK} />
          <circle cx="70" cy="56" r="3.5" fill={INK} />
          <path d="M55,66 Q60,70 65,66" fill="none" stroke={INK} strokeWidth="2.8" strokeLinecap="round" />
        </svg>
      );

    case 'Cattermelon':
      return (
        <svg viewBox="0 0 120 110" className="ek-art-svg" aria-hidden="true">
          {/* Green melon ears */}
          <polygon points="34,42 36,20 52,34" fill="#16a34a" stroke={INK} strokeWidth="3" strokeLinejoin="round" />
          <polygon points="86,42 84,20 68,34" fill="#16a34a" stroke={INK} strokeWidth="3" strokeLinejoin="round" />
          {/* Watermelon rind outer circle */}
          <circle cx="60" cy="62" r="32" fill="#16a34a" stroke={INK} strokeWidth="3.5" />
          <circle cx="60" cy="62" r="25" fill="#dcfce7" />
          <circle cx="60" cy="62" r="22" fill="#fb7185" stroke={INK} strokeWidth="2" />
          {/* Watermelon seeds + cute face */}
          <ellipse cx="45" cy="50" rx="2" ry="3.5" fill={INK} transform="rotate(-20 45 50)" />
          <ellipse cx="75" cy="50" rx="2" ry="3.5" fill={INK} transform="rotate(20 75 50)" />
          <ellipse cx="46" cy="74" rx="2" ry="3.5" fill={INK} transform="rotate(20 46 74)" />
          <ellipse cx="74" cy="74" rx="2" ry="3.5" fill={INK} transform="rotate(-20 74 74)" />
          <circle cx="52" cy="60" r="3.2" fill={INK} />
          <circle cx="68" cy="60" r="3.2" fill={INK} />
          <path d="M55,68 Q60,72 65,68" fill="none" stroke={INK} strokeWidth="2.6" strokeLinecap="round" />
        </svg>
      );

    case 'RainbowRalphingCat':
      return (
        <svg viewBox="0 0 120 110" className="ek-art-svg" aria-hidden="true">
          {/* White cat head */}
          <polygon points="34,36 36,16 50,28" fill="#ffffff" stroke={INK} strokeWidth="3" strokeLinejoin="round" />
          <polygon points="86,36 84,16 70,28" fill="#ffffff" stroke={INK} strokeWidth="3" strokeLinejoin="round" />
          <circle cx="60" cy="44" r="24" fill="#ffffff" stroke={INK} strokeWidth="3.2" />
          {/* Wide derpy eyes */}
          <circle cx="50" cy="40" r="5" fill="#ffffff" stroke={INK} strokeWidth="2.4" />
          <circle cx="70" cy="40" r="5" fill="#ffffff" stroke={INK} strokeWidth="2.4" />
          <circle cx="50" cy="40" r="2" fill={INK} />
          <circle cx="70" cy="40" r="2" fill={INK} />
          {/* Rainbow stream pouring from mouth! */}
          <rect x="44" y="54" width="32" height="46" rx="6" fill="#ef4444" stroke={INK} strokeWidth="3" />
          <rect x="49" y="54" width="22" height="45" fill="#f97316" />
          <rect x="53" y="54" width="14" height="45" fill="#facc15" />
          <rect x="57" y="54" width="10" height="45" fill="#22c55e" />
          <rect x="61" y="54" width="8" height="45" fill="#3b82f6" />
          <rect x="66" y="54" width="6" height="45" fill="#a855f7" />
          {/* Open mouth outline */}
          <ellipse cx="60" cy="54" rx="14" ry="7" fill="none" stroke={INK} strokeWidth="3" />
        </svg>
      );

    case 'ImplodingKitten':
      return (
        <svg viewBox="0 0 120 110" className="ek-art-svg" aria-hidden="true">
          <circle cx="60" cy="55" r="42" fill="#4c1d95" stroke={INK} strokeWidth="3.5" />
          <circle cx="60" cy="55" r="28" fill="#7c3aed" stroke="#facc15" strokeWidth="3" strokeDasharray="8 5" />
          <circle cx="60" cy="55" r="14" fill="#18181b" stroke={INK} strokeWidth="3" />
          <polygon points="44,36 48,22 56,33" fill="#facc15" stroke={INK} strokeWidth="2.5" strokeLinejoin="round" />
          <polygon points="76,36 72,22 64,33" fill="#facc15" stroke={INK} strokeWidth="2.5" strokeLinejoin="round" />
          <circle cx="54" cy="53" r="3.2" fill="#facc15" />
          <circle cx="66" cy="53" r="3.2" fill="#facc15" />
          <text x="60" y="96" textAnchor="middle" fill="#fef08a" fontSize="13" fontWeight="900">IMPLODE</text>
        </svg>
      );

    case 'Reverse':
      return (
        <svg viewBox="0 0 120 110" className="ek-art-svg" aria-hidden="true">
          <path d="M24,44 C36,18 84,18 96,44" fill="none" stroke="#ffffff" strokeWidth="8" strokeLinecap="round" />
          <polygon points="96,24 106,48 82,46" fill="#fde047" stroke={INK} strokeWidth="2.8" strokeLinejoin="round" />
          <path d="M96,68 C84,94 36,94 24,68" fill="none" stroke="#ffffff" strokeWidth="8" strokeLinecap="round" />
          <polygon points="24,88 14,64 38,66" fill="#fde047" stroke={INK} strokeWidth="2.8" strokeLinejoin="round" />
          <circle cx="60" cy="56" r="16" fill="#fed7aa" stroke={INK} strokeWidth="3" />
          <circle cx="55" cy="54" r="2.5" fill={INK} />
          <circle cx="65" cy="54" r="2.5" fill={INK} />
          <path d="M56,61 Q60,65 64,61" fill="none" stroke={INK} strokeWidth="2.4" strokeLinecap="round" />
        </svg>
      );

    case 'DrawFromTheBottom':
      return (
        <svg viewBox="0 0 120 110" className="ek-art-svg" aria-hidden="true">
          <rect x="34" y="16" width="52" height="16" rx="4" fill="#cbd5e1" stroke={INK} strokeWidth="2.6" />
          <rect x="34" y="36" width="52" height="16" rx="4" fill="#e2e8f0" stroke={INK} strokeWidth="2.6" />
          <rect x="34" y="58" width="52" height="18" rx="4" fill="#fde047" stroke={INK} strokeWidth="3" />
          <path d="M60,78 L60,98" stroke="#ffffff" strokeWidth="7" strokeLinecap="round" />
          <polygon points="46,88 74,88 60,104" fill="#ef4444" stroke={INK} strokeWidth="2.6" strokeLinejoin="round" />
        </svg>
      );

    case 'FeralCat':
      return (
        <svg viewBox="0 0 120 110" className="ek-art-svg" aria-hidden="true">
          <circle cx="60" cy="58" r="28" fill="#fb923c" stroke={INK} strokeWidth="3.5" />
          <polygon points="36,42 32,16 54,32" fill="#fb923c" stroke={INK} strokeWidth="3" strokeLinejoin="round" />
          <polygon points="84,42 88,16 66,32" fill="#fb923c" stroke={INK} strokeWidth="3" strokeLinejoin="round" />
          <circle cx="49" cy="54" r="5" fill="#fde047" stroke={INK} strokeWidth="2.2" />
          <circle cx="71" cy="54" r="5" fill="#fde047" stroke={INK} strokeWidth="2.2" />
          <circle cx="49" cy="54" r="2" fill={INK} />
          <circle cx="71" cy="54" r="2" fill={INK} />
          <text x="60" y="96" textAnchor="middle" fill="#ffffff" fontSize="14" fontWeight="900">★ WILD ★</text>
        </svg>
      );

    case 'StreakingKitten':
      return (
        <svg viewBox="0 0 120 110" className="ek-art-svg" aria-hidden="true">
          <path d="M60,14 L96,28 L92,66 C88,84 74,94 60,100 C46,94 32,84 28,66 L24,28 Z" fill="#fef08a" stroke={INK} strokeWidth="3.5" strokeLinejoin="round" />
          <circle cx="60" cy="56" r="19" fill="#ffffff" stroke={INK} strokeWidth="3" />
          <polygon points="45,44 46,29 56,39" fill="#ffffff" stroke={INK} strokeWidth="2.5" strokeLinejoin="round" />
          <polygon points="75,44 74,29 64,39" fill="#ffffff" stroke={INK} strokeWidth="2.5" strokeLinejoin="round" />
          <circle cx="53" cy="54" r="2.8" fill={INK} />
          <circle cx="67" cy="54" r="2.8" fill={INK} />
          <path d="M55,63 Q60,68 65,63" fill="none" stroke={INK} strokeWidth="2.5" strokeLinecap="round" />
        </svg>
      );

    case 'SuperSkip':
      return (
        <svg viewBox="0 0 120 110" className="ek-art-svg" aria-hidden="true">
          <polygon points="68,10 30,60 56,60 48,100 90,48 64,48" fill="#facc15" stroke={INK} strokeWidth="3.5" strokeLinejoin="round" />
          <text x="60" y="102" textAnchor="middle" fill="#ffffff" fontSize="12" fontWeight="900">SUPER SKIP</text>
        </svg>
      );

    case 'SwapTopAndBottom':
      return (
        <svg viewBox="0 0 120 110" className="ek-art-svg" aria-hidden="true">
          <rect x="24" y="16" width="44" height="22" rx="5" fill="#fde047" stroke={INK} strokeWidth="3" />
          <rect x="24" y="72" width="44" height="22" rx="5" fill="#bae6fd" stroke={INK} strokeWidth="3" />
          <path d="M84,26 L84,84" stroke="#ffffff" strokeWidth="6" strokeLinecap="round" />
          <polygon points="72,36 96,36 84,18" fill="#fde047" stroke={INK} strokeWidth="2.5" strokeLinejoin="round" />
          <polygon points="72,74 96,74 84,92" fill="#bae6fd" stroke={INK} strokeWidth="2.5" strokeLinejoin="round" />
        </svg>
      );

    case 'SeeTheFuture5x':
      return (
        <svg viewBox="0 0 120 110" className="ek-art-svg" aria-hidden="true">
          <circle cx="60" cy="54" r="34" fill="#a78bfa" stroke={INK} strokeWidth="3.5" />
          <circle cx="48" cy="42" r="9" fill="#ede9fe" opacity="0.7" />
          <text x="60" y="64" textAnchor="middle" fill="#fef08a" fontSize="30" fontWeight="900" stroke={INK} strokeWidth="1.5">5×</text>
          <rect x="34" y="88" width="52" height="12" rx="5" fill="#4c1d95" stroke={INK} strokeWidth="2.8" />
        </svg>
      );
  }
}
