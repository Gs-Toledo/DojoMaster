'use client';

import React from 'react';
import Avatar from '@mui/material/Avatar';
import { useI18n } from '@/lib/i18n';

export type PresetAvatarKey =
  | 'avatar-kids-m'
  | 'avatar-kids-f'
  | 'avatar-juvenil-m'
  | 'avatar-juvenil-f'
  | 'avatar-adult-m'
  | 'avatar-adult-f'
  | 'avatar-master-m'
  | 'avatar-master-f'
  | 'avatar-anonymized';

interface AvatarPresetStyle {
  bg: string;
  accent: string;
  belt: string;
  skin: string;
  hair: string;
  labelKey: string;
  styleVariant: 'kids' | 'juvenil' | 'adult' | 'master' | 'anonymized';
  feminine?: boolean;
}

const AVATAR_PRESETS: Record<PresetAvatarKey, AvatarPresetStyle> = {
  'avatar-kids-m': {
    bg: '#DBEAFE',
    accent: '#2563EB',
    belt: '#FACC15',
    skin: '#FCD9B6',
    hair: '#451A03',
    labelKey: 'avatar.kidsMale',
    styleVariant: 'kids',
  },
  'avatar-kids-f': {
    bg: '#FCE7F3',
    accent: '#DB2777',
    belt: '#FACC15',
    skin: '#FCD9B6',
    hair: '#581C87',
    labelKey: 'avatar.kidsFemale',
    styleVariant: 'kids',
    feminine: true,
  },
  'avatar-juvenil-m': {
    bg: '#DCFCE7',
    accent: '#16A34A',
    belt: '#2563EB',
    skin: '#F3C69F',
    hair: '#1E293B',
    labelKey: 'avatar.juvenilMale',
    styleVariant: 'juvenil',
  },
  'avatar-juvenil-f': {
    bg: '#FEF3C7',
    accent: '#D97706',
    belt: '#2563EB',
    skin: '#F3C69F',
    hair: '#7C2D12',
    labelKey: 'avatar.juvenilFemale',
    styleVariant: 'juvenil',
    feminine: true,
  },
  'avatar-adult-m': {
    bg: '#E2E8F0',
    accent: '#0F172A',
    belt: '#7C3AED',
    skin: '#E8B892',
    hair: '#0F172A',
    labelKey: 'avatar.adultMale',
    styleVariant: 'adult',
  },
  'avatar-adult-f': {
    bg: '#EDE9FE',
    accent: '#7C3AED',
    belt: '#7C3AED',
    skin: '#E8B892',
    hair: '#3B0764',
    labelKey: 'avatar.adultFemale',
    styleVariant: 'adult',
    feminine: true,
  },
  'avatar-master-m': {
    bg: '#FEE2E2',
    accent: '#991B1B',
    belt: '#111827',
    skin: '#E5B793',
    hair: '#94A3B8',
    labelKey: 'avatar.masterMale',
    styleVariant: 'master',
  },
  'avatar-master-f': {
    bg: '#FFEDD5',
    accent: '#C2410C',
    belt: '#111827',
    skin: '#E5B793',
    hair: '#CBD5E1',
    labelKey: 'avatar.masterFemale',
    styleVariant: 'master',
    feminine: true,
  },
  'avatar-anonymized': {
    bg: '#E5E7EB',
    accent: '#6B7280',
    belt: '#9CA3AF',
    skin: '#D1D5DB',
    hair: '#9CA3AF',
    labelKey: 'avatar.anonymized',
    styleVariant: 'anonymized',
  },
};

function isCustomImageUrl(value?: string | null): value is string {
  if (!value) {
    return false;
  }
  const trimmed = value.trim();
  return /^https?:\/\//i.test(trimmed) || /^data:image\//i.test(trimmed);
}

function resolvePresetKey(key?: string | null): PresetAvatarKey {
  if (key && key in AVATAR_PRESETS) {
    return key as PresetAvatarKey;
  }
  return 'avatar-adult-m';
}

export interface StudentAvatarProps {
  avatarUrl?: string | null;
  avatarKey?: string | null;
  resolvedAvatarUrl?: string | null;
  name?: string;
  size?: number;
}

function resolveCustomImageUrl(
  avatarUrl?: string | null,
  resolvedAvatarUrl?: string | null
): string | null {
  if (isCustomImageUrl(avatarUrl)) {
    return avatarUrl;
  }
  if (isCustomImageUrl(resolvedAvatarUrl)) {
    return resolvedAvatarUrl;
  }
  return null;
}

export function StudentAvatar({
  avatarUrl,
  avatarKey,
  resolvedAvatarUrl,
  name,
  size = 48,
}: StudentAvatarProps) {
  const { t } = useI18n();

  const customUrl = resolveCustomImageUrl(avatarUrl, resolvedAvatarUrl);

  if (customUrl) {
    return (
      <Avatar
        src={customUrl}
        alt={name || t('avatar.default')}
        sx={{ width: size, height: size }}
      />
    );
  }

  const presetKey = resolvePresetKey(avatarKey ?? resolvedAvatarUrl);
  const preset = AVATAR_PRESETS[presetKey];
  const label = name ? `${name} - ${t(preset.labelKey)}` : t(preset.labelKey);

  return (
    <Avatar
      sx={{
        width: size,
        height: size,
        bgcolor: preset.bg,
        overflow: 'hidden',
      }}
    >
      <svg
        width={size}
        height={size}
        viewBox="0 0 64 64"
        role="img"
        aria-label={label}
        data-avatar-key={presetKey}
      >
        <rect width="64" height="64" fill={preset.bg} />
        {preset.styleVariant === 'anonymized' ? (
          <>
            <circle cx="32" cy="24" r="11" fill={preset.accent} />
            <path d="M14 58 C14 44 50 44 50 58 Z" fill={preset.accent} />
            <line x1="26" y1="24" x2="38" y2="24" stroke="#F9FAFB" strokeWidth="2.5" strokeLinecap="round" />
          </>
        ) : (
          <>
            {/* Martial arts Gi shoulders */}
            <path d="M12 64 C12 46 22 40 32 40 C42 40 52 46 52 64 Z" fill="#FFFFFF" stroke={preset.accent} strokeWidth="2" />
            {/* Gi lapel V-neck */}
            <path d="M25 41 L32 52 L39 41" fill="none" stroke={preset.accent} strokeWidth="2.2" />
            {/* Belt */}
            <rect x="16" y="53" width="32" height="5" rx="2" fill={preset.belt} />
            {/* Head */}
            <circle
              cx="32"
              cy={preset.styleVariant === 'kids' ? 26 : 24}
              r={preset.styleVariant === 'kids' ? 11 : 12}
              fill={preset.skin}
            />
            {/* Hair / Headband */}
            {preset.feminine ? (
              <>
                <path d="M19 25 C19 14 45 14 45 25 C43 19 21 19 19 25 Z" fill={preset.hair} />
                <circle cx="44" cy="22" r="4" fill={preset.hair} />
              </>
            ) : (
              <path d="M20 22 C20 13 44 13 44 22 C41 18 23 18 20 22 Z" fill={preset.hair} />
            )}
            {/* Master headband stripe */}
            {preset.styleVariant === 'master' && (
              <rect x="20" y="18" width="24" height="3.5" rx="1.5" fill={preset.accent} />
            )}
            {/* Eyes */}
            <circle cx="28" cy={preset.styleVariant === 'kids' ? 27 : 25} r="1.4" fill="#1E293B" />
            <circle cx="36" cy={preset.styleVariant === 'kids' ? 27 : 25} r="1.4" fill="#1E293B" />
          </>
        )}
      </svg>
    </Avatar>
  );
}
