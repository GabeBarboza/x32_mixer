import React, { useCallback, useEffect, useRef, useState } from 'react';
import { sanitizeChannelName } from '../../audio/x32Scale';

export interface EditableChannelNameProps {
  channelNumber: number; // 1-based (1..32)
  name: string;
  color: { bg: string; fg: string; accent: string };
  onCommit: (sanitizedName: string) => void;
}

function filterAscii12(value: string): string {
  let cleaned = '';
  for (let i = 0; i < value.length && cleaned.length < 12; i++) {
    const code = value.charCodeAt(i);
    if (code >= 0x20 && code <= 0x7e) {
      cleaned += value[i];
    }
  }
  return cleaned;
}

export const EditableChannelName = React.memo(function EditableChannelName({
  channelNumber,
  name,
  color,
  onCommit,
}: EditableChannelNameProps) {
  const [isEditing, setIsEditing] = useState(false);
  const [draft, setDraft] = useState('');
  const inputRef = useRef<HTMLInputElement>(null);
  const skipBlurRef = useRef(false);

  const fallback = `CH ${channelNumber}`;
  const displayName = sanitizeChannelName(name, fallback);

  useEffect(() => {
    if (isEditing && inputRef.current) {
      inputRef.current.focus();
      inputRef.current.select();
    }
  }, [isEditing]);

  const startEditing = useCallback(() => {
    skipBlurRef.current = false;
    setDraft(sanitizeChannelName(name, ''));
    setIsEditing(true);
  }, [name]);

  const commit = useCallback(() => {
    if (skipBlurRef.current) return;
    skipBlurRef.current = true;
    const sanitized = sanitizeChannelName(draft, '');
    setIsEditing(false);
    onCommit(sanitized);
  }, [draft, onCommit]);

  const cancel = useCallback(() => {
    skipBlurRef.current = true;
    setIsEditing(false);
  }, []);

  const handleChange = useCallback((e: React.ChangeEvent<HTMLInputElement>) => {
    setDraft(filterAscii12(e.target.value));
  }, []);

  const handleKeyDown = useCallback(
    (e: React.KeyboardEvent<HTMLInputElement>) => {
      e.stopPropagation();
      if (e.key === 'Enter') {
        e.preventDefault();
        commit();
      } else if (e.key === 'Escape') {
        e.preventDefault();
        cancel();
      }
    },
    [commit, cancel],
  );

  const handleDisplayKeyDown = useCallback(
    (e: React.KeyboardEvent<HTMLDivElement>) => {
      if (e.key === 'Enter' || e.key === ' ') {
        e.preventDefault();
        startEditing();
      }
    },
    [startEditing],
  );

  const style: React.CSSProperties = {
    backgroundColor: color.bg,
    color: color.fg,
    borderColor: color.accent,
  };

  if (isEditing) {
    return (
      <div
        className="strip-scribble is-editing"
        data-testid={`channel-scribble-${channelNumber}`}
        style={style}
      >
        <input
          ref={inputRef}
          type="text"
          className="strip-scribble-input"
          data-testid={`channel-name-input-${channelNumber}`}
          aria-label={`CH ${channelNumber} Name`}
          value={draft}
          maxLength={12}
          onChange={handleChange}
          onKeyDown={handleKeyDown}
          onBlur={commit}
          onPointerDown={(e) => e.stopPropagation()}
          onTouchStart={(e) => e.stopPropagation()}
          style={{ color: color.fg }}
        />
      </div>
    );
  }

  return (
    <div
      className="strip-scribble is-editable"
      data-testid={`channel-scribble-${channelNumber}`}
      role="button"
      tabIndex={0}
      aria-label={`Edit CH ${channelNumber} name: ${displayName}`}
      style={style}
      title={`${displayName} (clique para editar)`}
      onClick={startEditing}
      onKeyDown={handleDisplayKeyDown}
    >
      {displayName}
    </div>
  );
});
