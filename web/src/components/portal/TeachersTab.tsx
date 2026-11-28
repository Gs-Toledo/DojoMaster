'use client';

import React from 'react';
import {
  Alert,
  Box,
  Card,
  CardContent,
  Chip,
  Stack,
  Typography,
} from '@mui/material';
import SchoolIcon from '@mui/icons-material/School';
import type { MemberProfileDto } from '@/lib/api/types';
import { useI18n } from '@/lib/i18n';

export interface TeachersTabProps {
  profile: MemberProfileDto;
}

export function TeachersTab({ profile }: TeachersTabProps) {
  const { t } = useI18n();
  const assignedTeachers = profile.teachers ?? [];

  return (
    <Stack spacing={2.5}>
      <Typography variant="h6">{t('portal.teachers.title')}</Typography>

      {assignedTeachers.length === 0 ? (
        <Alert severity="info">{t('portal.teachers.empty')}</Alert>
      ) : (
        <Stack spacing={2}>
          {assignedTeachers.map((teacher) => (
            <Card key={teacher.id} variant="outlined">
              <CardContent>
                <Stack spacing={1.25}>
                  <Stack direction="row" spacing={1} alignItems="center">
                    <SchoolIcon color="primary" fontSize="small" />
                    <Typography variant="subtitle1" fontWeight={700}>
                      {teacher.fullName}
                    </Typography>
                  </Stack>

                  {teacher.email && (
                    <Typography variant="body2" color="text.secondary">
                      <strong>{t('portal.teachers.emailLabel')}:</strong> {teacher.email}
                    </Typography>
                  )}

                  {teacher.phoneWhatsapp && (
                    <Typography variant="body2" color="text.secondary">
                      <strong>{t('portal.teachers.whatsappLabel')}:</strong> {teacher.phoneWhatsapp}
                    </Typography>
                  )}

                  {teacher.modalities && teacher.modalities.length > 0 && (
                    <Box>
                      <Typography variant="caption" color="text.secondary" display="block" sx={{ mb: 0.75 }}>
                        {t('portal.teachers.modalitiesLabel')}
                      </Typography>
                      <Stack direction="row" spacing={1} useFlexGap flexWrap="wrap">
                        {teacher.modalities.map((mod) => (
                          <Chip key={mod.id} label={mod.name} size="small" variant="outlined" />
                        ))}
                      </Stack>
                    </Box>
                  )}
                </Stack>
              </CardContent>
            </Card>
          ))}
        </Stack>
      )}
    </Stack>
  );
}
