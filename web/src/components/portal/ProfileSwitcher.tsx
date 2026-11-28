'use client';

import React from 'react';
import Box from '@mui/material/Box';
import Chip from '@mui/material/Chip';
import Paper from '@mui/material/Paper';
import Stack from '@mui/material/Stack';
import Typography from '@mui/material/Typography';
import { StudentAvatar } from '@/components/StudentAvatar';
import type { MemberProfileDto } from '@/lib/api/types';
import { useI18n } from '@/lib/i18n';

export interface ProfileSwitcherProps {
  profiles: MemberProfileDto[];
  selectedProfileId: string;
  currentUserId?: string | null;
  onSelectProfile: (profileId: string) => void;
}

export function ProfileSwitcher({
  profiles,
  selectedProfileId,
  currentUserId,
  onSelectProfile,
}: ProfileSwitcherProps) {
  const { t } = useI18n();

  return (
    <Paper variant="outlined" sx={{ p: 2, mb: 3 }}>
      <Typography variant="subtitle2" color="text.secondary" sx={{ mb: 1.5 }}>
        {t('portal.profileSwitcher')}
      </Typography>
      <Stack direction="row" spacing={1.5} useFlexGap flexWrap="wrap">
        {profiles.map((profile) => {
          const isSelected = profile.id === selectedProfileId;
          const isSelf = Boolean(currentUserId && profile.userId === currentUserId);
          const relationBadge = isSelf
            ? t('portal.badgeSelf')
            : t('portal.badgeDependent');

          return (
            <Chip
              key={profile.id}
              clickable
              color={isSelected ? 'primary' : 'default'}
              variant={isSelected ? 'filled' : 'outlined'}
              onClick={() => onSelectProfile(profile.id)}
              aria-pressed={isSelected}
              data-testid={`profile-chip-${profile.id}`}
              avatar={
                <Box sx={{ display: 'inline-flex', alignItems: 'center' }}>
                  <StudentAvatar
                    avatarUrl={profile.avatarUrl}
                    resolvedAvatarUrl={profile.resolvedAvatarUrl}
                    name={profile.fullName}
                    size={28}
                  />
                </Box>
              }
              label={
                <Stack direction="row" spacing={1} alignItems="center">
                  <Typography component="span" variant="body2" fontWeight={isSelected ? 700 : 500}>
                    {profile.fullName}
                  </Typography>
                  <Box
                    component="span"
                    sx={{
                      px: 0.75,
                      py: 0.125,
                      borderRadius: 1,
                      fontSize: '0.7rem',
                      fontWeight: 700,
                      bgcolor: isSelected ? 'rgba(255,255,255,0.22)' : 'action.selected',
                      color: isSelected ? 'common.white' : 'text.secondary',
                    }}
                  >
                    {relationBadge}
                  </Box>
                </Stack>
              }
              sx={{
                height: 'auto',
                py: 0.75,
                px: 0.5,
                borderRadius: 3,
                '& .MuiChip-avatar': {
                  width: 28,
                  height: 28,
                  ml: 0.75,
                },
              }}
            />
          );
        })}
      </Stack>
    </Paper>
  );
}
