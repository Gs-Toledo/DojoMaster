'use client';

import React, { useEffect, useState } from 'react';
import SportsMartialArtsIcon from '@mui/icons-material/SportsMartialArts';
import Alert from '@mui/material/Alert';
import Avatar from '@mui/material/Avatar';
import Box from '@mui/material/Box';
import Button from '@mui/material/Button';
import Card from '@mui/material/Card';
import CardContent from '@mui/material/CardContent';
import CircularProgress from '@mui/material/CircularProgress';
import Container from '@mui/material/Container';
import Stack from '@mui/material/Stack';
import Step from '@mui/material/Step';
import StepLabel from '@mui/material/StepLabel';
import Stepper from '@mui/material/Stepper';
import Typography from '@mui/material/Typography';
import { ApiClientError, apiClient } from '@/lib/api/client';
import type { AcademyBrandingDto, ModalityDto, StudentDetailDto } from '@/lib/api/types';
import { useI18n } from '@/lib/i18n';
import { useTenantTheme } from '@/lib/theme/TenantThemeProvider';
import { EnrollmentSuccess } from './EnrollmentSuccess';
import { GuardianStep } from './GuardianStep';
import { ParqStep } from './ParqStep';
import { PersonalInfoStep } from './PersonalInfoStep';
import { WaiverSignatureStep } from './WaiverSignatureStep';
import {
  type EnrollmentFormData,
  buildEnrollStudentPayload,
  createInitialEnrollmentFormData,
  isMinorFromBirthDate,
} from './types';

export interface PublicEnrollmentFormProps {
  slug: string;
}

export function PublicEnrollmentForm({ slug }: PublicEnrollmentFormProps) {
  const { t, translateApiError } = useI18n();
  const { branding, setBranding } = useTenantTheme();

  const [academy, setAcademy] = useState<AcademyBrandingDto | null>(null);
  const [modalities, setModalities] = useState<ModalityDto[]>([]);
  const [loadingAcademy, setLoadingAcademy] = useState(true);
  const [academyError, setAcademyError] = useState<string | null>(null);

  const [activeStep, setActiveStep] = useState(0);
  const [formData, setFormData] = useState<EnrollmentFormData>(createInitialEnrollmentFormData);
  const [stepError, setStepError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);
  const [enrolledStudent, setEnrolledStudent] = useState<StudentDetailDto | null>(null);

  useEffect(() => {
    let active = true;
    const normalizedSlug = slug.trim().toLowerCase();

    async function loadAcademy() {
      setLoadingAcademy(true);
      setAcademyError(null);
      try {
        const encodedSlug = encodeURIComponent(normalizedSlug);
        const [dto, publicModalities] = await Promise.all([
          apiClient.get<AcademyBrandingDto>(
            `/api/public/academies/${encodedSlug}/branding`,
            { authenticated: false }
          ),
          apiClient
            .get<ModalityDto[]>(
              `/api/public/academies/${encodedSlug}/modalities`,
              { authenticated: false }
            )
            .catch(() => [] as ModalityDto[]),
        ]);
        if (!active) {
          return;
        }
        setAcademy(dto);
        setBranding(dto);
        setModalities(
          Array.isArray(publicModalities)
            ? publicModalities.filter((modality) => modality.isActive)
            : []
        );
      } catch (error) {
        if (!active) {
          return;
        }
        if (error instanceof ApiClientError) {
          setAcademyError(translateApiError(error.errorCode, error.apiMessage));
        } else {
          setAcademyError(t('enrollment.academyNotFound'));
        }
      } finally {
        if (active) {
          setLoadingAcademy(false);
        }
      }
    }

    loadAcademy();
    return () => {
      active = false;
    };
  }, [slug, setBranding, t, translateApiError]);

  const steps = [
    t('enrollment.stepPersonal'),
    t('enrollment.stepGuardian'),
    t('enrollment.stepParq'),
    t('enrollment.stepSignature'),
  ];

  const validatePersonalStep = (): string | null => {
    if (!formData.fullName.trim()) {
      return t('enrollment.validation.fullNameRequired');
    }
    if (!formData.birthDate) {
      return t('enrollment.validation.birthDateRequired');
    }
    return null;
  };

  const validateGuardianStep = (): string | null => {
    if (!isMinorFromBirthDate(formData.birthDate)) {
      return null;
    }
    const g = formData.guardian;
    const requiredFields = [g.fullName, g.rg, g.cpf, g.email, g.phoneWhatsapp, g.password];
    if (requiredFields.some((field) => !field.trim())) {
      return t('enrollment.validation.guardianRequired');
    }
    return null;
  };

  const validateSignatureStep = (): string | null => {
    if (!formData.waiverAccepted) {
      return t('enrollment.validation.waiverRequired');
    }
    if (!formData.lgpdConsentAccepted) {
      return t('enrollment.validation.lgpdRequired');
    }
    if (!formData.waiverStudentSignatureBase64) {
      return t('enrollment.validation.studentSignatureRequired');
    }
    if (isMinorFromBirthDate(formData.birthDate) && !formData.waiverGuardianSignatureBase64) {
      return t('enrollment.validation.guardianSignatureRequired');
    }
    return null;
  };

  const validateStep = (step: number): string | null => {
    if (step === 0) {
      return validatePersonalStep();
    }
    if (step === 1) {
      return validateGuardianStep();
    }
    if (step === 3) {
      return validateSignatureStep();
    }
    return null;
  };

  const handleNext = () => {
    const error = validateStep(activeStep);
    if (error) {
      setStepError(error);
      return;
    }

    setStepError(null);

    // Pre-fill Step 4 location from Step 1 city/state if still empty
    if (activeStep === 0 && !formData.location.trim()) {
      const city = formData.address.city.trim();
      const state = formData.address.state.trim();
      if (city || state) {
        const autoLocation = [city, state].filter(Boolean).join(' / ');
        setFormData((prev) => ({ ...prev, location: autoLocation }));
      }
    }

    setActiveStep((prev) => Math.min(prev + 1, steps.length - 1));
  };

  const handleBack = () => {
    setStepError(null);
    setActiveStep((prev) => Math.max(prev - 1, 0));
  };

  const handleSubmit = async (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const error = validateStep(3);
    if (error) {
      setStepError(error);
      return;
    }

    setStepError(null);
    setSubmitting(true);

    try {
      const payload = buildEnrollStudentPayload(formData);
      const result = await apiClient.post<StudentDetailDto>(
        `/api/public/academies/${encodeURIComponent(slug.trim().toLowerCase())}/enroll`,
        payload,
        { authenticated: false }
      );
      setEnrolledStudent(result);
    } catch (err) {
      if (err instanceof ApiClientError) {
        setStepError(translateApiError(err.errorCode, err.apiMessage));
      } else {
        setStepError(translateApiError('UNKNOWN_ERROR'));
      }
    } finally {
      setSubmitting(false);
    }
  };

  const displayBranding = academy ?? branding;
  const academyName = displayBranding?.name || t('common.appName');

  if (loadingAcademy) {
    return (
      <Box
        sx={{
          minHeight: '100vh',
          display: 'flex',
          alignItems: 'center',
          justifyContent: 'center',
          bgcolor: 'background.default',
        }}
      >
        <Stack spacing={2} alignItems="center">
          <CircularProgress />
          <Typography variant="body2" color="text.secondary">
            {t('enrollment.loadingAcademy')}
          </Typography>
        </Stack>
      </Box>
    );
  }

  if (academyError) {
    return (
      <Box
        sx={{
          minHeight: '100vh',
          display: 'flex',
          alignItems: 'center',
          justifyContent: 'center',
          bgcolor: 'background.default',
          py: 4,
        }}
      >
        <Container maxWidth="sm">
          <Alert severity="error" role="alert">
            {academyError}
          </Alert>
        </Container>
      </Box>
    );
  }

  return (
    <Box sx={{ minHeight: '100vh', bgcolor: 'background.default', pb: 6 }}>
      {/* Branded Hero / Banner */}
      <Box
        sx={{
          bgcolor: 'primary.main',
          color: 'primary.contrastText',
          backgroundImage: displayBranding?.bannerUrl
            ? `linear-gradient(rgba(15, 23, 42, 0.65), rgba(15, 23, 42, 0.72)), url(${displayBranding.bannerUrl})`
            : undefined,
          backgroundSize: 'cover',
          backgroundPosition: 'center',
          py: 4,
          mb: 4,
          borderBottom: '4px solid',
          borderColor: 'secondary.main',
        }}
      >
        <Container maxWidth="md">
          <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2.5} alignItems="center">
            {displayBranding?.logoUrl ? (
              <Avatar
                src={displayBranding.logoUrl}
                alt={academyName}
                sx={{ width: 72, height: 72, border: '2px solid rgba(255,255,255,0.85)' }}
              />
            ) : (
              <Avatar
                sx={{
                  width: 72,
                  height: 72,
                  bgcolor: 'secondary.main',
                  border: '2px solid rgba(255,255,255,0.85)',
                }}
              >
                <SportsMartialArtsIcon fontSize="large" />
              </Avatar>
            )}

            <Box textAlign={{ xs: 'center', sm: 'left' }}>
              <Typography variant="h4" component="h1" sx={{ color: '#FFFFFF' }}>
                {academyName}
              </Typography>
              <Typography variant="subtitle1" sx={{ color: 'rgba(255,255,255,0.9)' }}>
                {t('enrollment.title')}
              </Typography>
              {displayBranding?.addressDisplay && (
                <Typography variant="body2" sx={{ color: 'rgba(255,255,255,0.8)', mt: 0.5 }}>
                  {displayBranding.addressDisplay}
                </Typography>
              )}
            </Box>
          </Stack>
        </Container>
      </Box>

      <Container maxWidth="md">
        <Card elevation={2}>
          <CardContent sx={{ p: { xs: 2.5, sm: 4 } }}>
            {enrolledStudent ? (
              <EnrollmentSuccess student={enrolledStudent} academyName={academyName} />
            ) : (
              <Box component="form" onSubmit={handleSubmit} noValidate>
                <Stepper activeStep={activeStep} alternativeLabel sx={{ mb: 4 }}>
                  {steps.map((label) => (
                    <Step key={label}>
                      <StepLabel>{label}</StepLabel>
                    </Step>
                  ))}
                </Stepper>

                {stepError && (
                  <Alert severity="error" role="alert" sx={{ mb: 3 }}>
                    {stepError}
                  </Alert>
                )}

                {activeStep === 0 && (
                  <PersonalInfoStep
                    data={formData}
                    modalities={modalities}
                    onChange={setFormData}
                  />
                )}
                {activeStep === 1 && (
                  <GuardianStep data={formData} onChange={setFormData} />
                )}
                {activeStep === 2 && <ParqStep data={formData} onChange={setFormData} />}
                {activeStep === 3 && (
                  <WaiverSignatureStep data={formData} onChange={setFormData} />
                )}

                <Stack
                  direction="row"
                  justifyContent="space-between"
                  alignItems="center"
                  sx={{ mt: 4, pt: 2, borderTop: '1px solid', borderColor: 'divider' }}
                >
                  <Button
                    type="button"
                    variant="outlined"
                    onClick={handleBack}
                    disabled={activeStep === 0 || submitting}
                  >
                    {t('common.back')}
                  </Button>

                  {activeStep < steps.length - 1 ? (
                    <Button type="button" variant="contained" onClick={handleNext}>
                      {t('common.next')}
                    </Button>
                  ) : (
                    <Button
                      type="submit"
                      variant="contained"
                      size="large"
                      disabled={submitting}
                    >
                      {submitting
                        ? t('enrollment.submitting')
                        : t('enrollment.submitButton')}
                    </Button>
                  )}
                </Stack>
              </Box>
            )}
          </CardContent>
        </Card>
      </Container>
    </Box>
  );
}
