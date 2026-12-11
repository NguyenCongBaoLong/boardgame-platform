import { NINJA_CARD_META, type NinjaCard } from '../types/ninja';

interface NinjaCardViewProps {
  card: NinjaCard;
  selected?: boolean;
  playable?: boolean;
  disabled?: boolean;
  onClick?: () => void;
}

export function NinjaCardView({
  card,
  selected = false,
  playable = false,
  disabled = false,
  onClick,
}: NinjaCardViewProps) {
  const meta = NINJA_CARD_META[card.type];
  const interactive = Boolean(onClick) && !disabled;

  return (
    <button
      type="button"
      className={[
        'nj-card',
        `tone-${meta.tone}`,
        selected ? 'is-selected' : '',
        playable ? 'is-playable' : '',
      ]
        .filter(Boolean)
        .join(' ')}
      onClick={onClick}
      disabled={!interactive}
      aria-pressed={selected}
      title={`${meta.title}: ${meta.desc}`}
    >
      <div className="nj-card-top">
        <span className="nj-phase-badge">
          {meta.phaseLabel}
          {card.priority && card.priority > 0 ? ` · #${card.priority}` : ''}
        </span>
      </div>
      <div className="nj-card-icon" aria-hidden="true">
        {meta.icon}
      </div>
      <div className="nj-card-title">{meta.title}</div>
      <div className="nj-card-desc">{meta.desc}</div>
    </button>
  );
}
