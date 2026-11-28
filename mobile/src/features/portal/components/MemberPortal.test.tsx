import React from 'react';
import { fireEvent, render, waitFor } from '@testing-library/react-native';
import { QueryClient } from '@tanstack/react-query';
import * as Clipboard from 'expo-clipboard';
import * as DocumentPicker from 'expo-document-picker';
import * as FileSystem from 'expo-file-system';
import * as Sharing from 'expo-sharing';
import { ApiClient, createMemoryTokenStorage } from '@dojomaster/shared/client';
import type { CurrentUserDto, MemberProfileDto } from '@dojomaster/shared/types';
import { AuthProvider } from '@/providers/AuthContext';
import { QueryProvider } from '@/providers/QueryProvider';
import { TenantThemeProvider } from '@/providers/TenantThemeProvider';
import { MemberPortal } from './MemberPortal';

function createJsonResponse(body: unknown, status = 200): Response {
  return {
    ok: status >= 200 && status < 300,
    status,
    statusText: status === 200 ? 'OK' : 'Error',
    headers: new Headers({ 'content-type': 'application/json' }),
    json: async () => body,
    text: async () => JSON.stringify(body),
  } as unknown as Response;
}

const GUARDIAN_USER: CurrentUserDto = {
  id: 'guardian-user-1',
  academyId: 'acad-1',
  email: 'responsavel@bushido.com',
  cpf: '11122233344',
  role: 'Member',
};

function createFixtureProfiles(): MemberProfileDto[] {
  return [
    {
      id: 'student-1',
      academyId: 'acad-1',
      userId: null,
      guardianUserId: 'guardian-user-1',
      fullName: 'Lucas Silva',
      cpf: '12345678901',
      birthDate: '2014-05-10',
      sex: 'M',
      avatarUrl: null,
      resolvedAvatarUrl: '/avatars/kids-m.png',
      addressJson: null,
      email: 'lucas@bushido.com',
      phone: '(21) 99999-1111',
      enrollmentDate: '2025-01-15',
      planType: 'Mensal',
      paymentMethod: 'Pix',
      otherModalityName: null,
      status: 'Active',
      medicalCertificateStatus: 'PendingUpload',
      medicalCertificateUrl: null,
      medicalCertificateValidUntil: null,
      legacyPaperSigned: false,
      waiverAcceptedAtUtc: '2025-01-15T12:00:00Z',
      waiverIp: '127.0.0.1',
      waiverStudentSignatureUrl: null,
      waiverGuardianSignatureUrl: null,
      lgpdConsentAcceptedAtUtc: '2025-01-15T12:00:00Z',
      lgpdConsentVersion: '1.0',
      latestParq: {
        id: 'parq-1',
        q1HeartBp: true,
        q2ChestPain: false,
        q3Dizziness: false,
        q4BoneJoint: false,
        q5ContinuousMedication: false,
        q6HeartBpTreatment: false,
        q7SurgeryOrTreatment: false,
        q8OtherReason: false,
        hasPositiveAnswer: true,
        signedAtUtc: '2025-01-15T12:00:00Z',
      },
      modalityIds: ['mod-1'],
      teacherIds: ['teacher-1'],
      modalities: [{ id: 'mod-1', name: 'Jiu-Jitsu' }],
      teachers: [
        {
          id: 'teacher-1',
          fullName: 'Sensei Carlos',
          email: 'carlos@bushido.com',
          phoneWhatsapp: '(21) 98888-0001',
          modalities: [{ id: 'mod-1', name: 'Jiu-Jitsu' }],
        },
      ],
      comorbidityFlags: [
        {
          id: 'flag-1',
          studentId: 'student-1',
          createdByUserId: 'teacher-1',
          title: 'Asma leve',
          description: 'Manter bombinha na mochila.',
          severity: 'Attention',
          isActive: true,
          createdAtUtc: '2025-02-01T10:00:00Z',
        },
      ],
      invoices: [
        {
          id: 'inv-1',
          studentId: 'student-1',
          subscriptionId: 'sub-1',
          externalChargeId: 'ext-1',
          amountCents: 18000,
          paidAmountCents: null,
          dueDate: '2026-12-10',
          status: 'Pending',
          boletoUrl: 'https://boleto.example.com/inv-1',
          boletoBarcode: '23793.38128 60000.000003 00000.000400 1 84340000018000',
          pixCopyPaste: '00020126580014BR.GOV.BCB.PIX0136lucas-pix-code',
          paidAtUtc: null,
          manualPaymentMethod: null,
          canceledReason: null,
        },
      ],
      openInvoices: [
        {
          id: 'inv-1',
          studentId: 'student-1',
          subscriptionId: 'sub-1',
          externalChargeId: 'ext-1',
          amountCents: 18000,
          paidAmountCents: null,
          dueDate: '2026-12-10',
          status: 'Pending',
          boletoUrl: 'https://boleto.example.com/inv-1',
          boletoBarcode: '23793.38128 60000.000003 00000.000400 1 84340000018000',
          pixCopyPaste: '00020126580014BR.GOV.BCB.PIX0136lucas-pix-code',
          paidAtUtc: null,
          manualPaymentMethod: null,
          canceledReason: null,
        },
      ],
      isUpToDate: false,
      openInvoicesCount: 1,
      overdueInvoicesCount: 0,
    },
    {
      id: 'student-2',
      academyId: 'acad-1',
      userId: null,
      guardianUserId: 'guardian-user-1',
      fullName: 'Marina Silva',
      cpf: '98765432100',
      birthDate: '2016-08-22',
      sex: 'F',
      avatarUrl: null,
      resolvedAvatarUrl: '/avatars/kids-f.png',
      addressJson: null,
      email: 'marina@bushido.com',
      phone: '(21) 99999-2222',
      enrollmentDate: '2025-03-01',
      planType: 'Trimestral',
      paymentMethod: 'BoletoBolix',
      otherModalityName: null,
      status: 'Active',
      medicalCertificateStatus: 'Approved',
      medicalCertificateUrl: null,
      medicalCertificateValidUntil: '2027-03-01',
      legacyPaperSigned: false,
      waiverAcceptedAtUtc: '2025-03-01T12:00:00Z',
      waiverIp: '127.0.0.1',
      waiverStudentSignatureUrl: null,
      waiverGuardianSignatureUrl: null,
      lgpdConsentAcceptedAtUtc: '2025-03-01T12:00:00Z',
      lgpdConsentVersion: '1.0',
      latestParq: {
        id: 'parq-2',
        q1HeartBp: false,
        q2ChestPain: false,
        q3Dizziness: false,
        q4BoneJoint: false,
        q5ContinuousMedication: false,
        q6HeartBpTreatment: false,
        q7SurgeryOrTreatment: false,
        q8OtherReason: false,
        hasPositiveAnswer: false,
        signedAtUtc: '2025-03-01T12:00:00Z',
      },
      modalityIds: ['mod-2'],
      teacherIds: ['teacher-2'],
      modalities: [{ id: 'mod-2', name: 'Judô' }],
      teachers: [
        {
          id: 'teacher-2',
          fullName: 'Sensei Fernanda',
          email: 'fernanda@bushido.com',
          phoneWhatsapp: '(21) 98888-0002',
          modalities: [{ id: 'mod-2', name: 'Judô' }],
        },
      ],
      comorbidityFlags: [],
      invoices: [
        {
          id: 'inv-2',
          studentId: 'student-2',
          subscriptionId: 'sub-2',
          externalChargeId: 'ext-2',
          amountCents: 25000,
          paidAmountCents: null,
          dueDate: '2026-12-15',
          status: 'Overdue',
          boletoUrl: null,
          boletoBarcode: '34191.09008 63571.277308 71444.640008 8 84390000025000',
          pixCopyPaste: '00020126580014BR.GOV.BCB.PIX0136marina-pix-code',
          paidAtUtc: null,
          manualPaymentMethod: null,
          canceledReason: null,
        },
      ],
      openInvoices: [
        {
          id: 'inv-2',
          studentId: 'student-2',
          subscriptionId: 'sub-2',
          externalChargeId: 'ext-2',
          amountCents: 25000,
          paidAmountCents: null,
          dueDate: '2026-12-15',
          status: 'Overdue',
          boletoUrl: null,
          boletoBarcode: '34191.09008 63571.277308 71444.640008 8 84390000025000',
          pixCopyPaste: '00020126580014BR.GOV.BCB.PIX0136marina-pix-code',
          paidAtUtc: null,
          manualPaymentMethod: null,
          canceledReason: null,
        },
      ],
      isUpToDate: false,
      openInvoicesCount: 1,
      overdueInvoicesCount: 1,
    },
  ];
}

function renderPortal(fetchImpl: typeof fetch, initialTab?: 'financial' | 'health' | 'teachers') {
  const queryClient = new QueryClient({
    defaultOptions: {
      queries: { retry: false, gcTime: 0 },
      mutations: { retry: false, gcTime: 0 },
    },
  });

  const tokenStorage = createMemoryTokenStorage({
    accessToken: 'jwt-member-token',
    refreshToken: 'jwt-member-refresh',
  });

  const client = new ApiClient({
    baseUrl: 'http://localhost:5000',
    tokenStorage,
    fetchImpl,
  });

  return render(
    <QueryProvider client={queryClient}>
      <TenantThemeProvider client={client}>
        <AuthProvider client={client}>
          <MemberPortal initialTab={initialTab} />
        </AuthProvider>
      </TenantThemeProvider>
    </QueryProvider>
  );
}

describe('MemberPortal', () => {
  beforeEach(() => {
    jest.clearAllMocks();
  });

  it('switches between guardian dependents and updates invoices and teachers', async () => {
    const profiles = createFixtureProfiles();
    const fetchMock = jest.fn<ReturnType<typeof fetch>, Parameters<typeof fetch>>(
      async (input) => {
        const url = String(input);
        if (url.endsWith('/api/auth/me')) {
          return createJsonResponse(GUARDIAN_USER);
        }
        if (url.endsWith('/api/me/profiles')) {
          return createJsonResponse(profiles);
        }
        return createJsonResponse({ errorCode: 'UNKNOWN_ERROR', message: 'Unexpected' }, 404);
      }
    );

    const { getByTestId, queryByTestId, getByText } = renderPortal(fetchMock);

    await waitFor(() => {
      expect(getByTestId('open-invoice-inv-1')).toBeTruthy();
      expect(queryByTestId('open-invoice-inv-2')).toBeNull();
    });

    fireEvent.press(getByTestId('profile-chip-student-2'));

    await waitFor(() => {
      expect(getByTestId('open-invoice-inv-2')).toBeTruthy();
      expect(queryByTestId('open-invoice-inv-1')).toBeNull();
    });

    fireEvent.press(getByTestId('tab-teachers'));

    await waitFor(() => {
      expect(getByTestId('teacher-card-teacher-2')).toBeTruthy();
      expect(getByText('Sensei Fernanda')).toBeTruthy();
    });

    fireEvent.press(getByTestId('profile-chip-student-1'));

    await waitFor(() => {
      expect(getByTestId('teacher-card-teacher-1')).toBeTruthy();
      expect(getByText('Sensei Carlos')).toBeTruthy();
    });
  });

  it('copies pix and boleto barcode with snackbar feedback', async () => {
    const profiles = createFixtureProfiles();
    const fetchMock = jest.fn<ReturnType<typeof fetch>, Parameters<typeof fetch>>(
      async (input) => {
        const url = String(input);
        if (url.endsWith('/api/auth/me')) {
          return createJsonResponse(GUARDIAN_USER);
        }
        if (url.endsWith('/api/me/profiles')) {
          return createJsonResponse(profiles);
        }
        return createJsonResponse({ errorCode: 'UNKNOWN_ERROR', message: 'Unexpected' }, 404);
      }
    );

    const { getByTestId, getByText } = renderPortal(fetchMock);

    await waitFor(() => {
      expect(getByTestId('button-copy-pix-inv-1')).toBeTruthy();
    });

    fireEvent.press(getByTestId('button-copy-pix-inv-1'));

    await waitFor(() => {
      expect(Clipboard.setStringAsync).toHaveBeenCalledWith(
        '00020126580014BR.GOV.BCB.PIX0136lucas-pix-code'
      );
      expect(getByText('Código Pix copiado para a área de transferência!')).toBeTruthy();
    });

    fireEvent.press(getByTestId('button-copy-barcode-inv-1'));

    await waitFor(() => {
      expect(Clipboard.setStringAsync).toHaveBeenCalledWith(
        '23793.38128 60000.000003 00000.000400 1 84340000018000'
      );
      expect(getByText('Linha digitável copiada para a área de transferência!')).toBeTruthy();
    });
  });

  it('downloads and shares official enrollment pdf with auth header', async () => {
    const profiles = createFixtureProfiles();
    const fetchMock = jest.fn<ReturnType<typeof fetch>, Parameters<typeof fetch>>(
      async (input) => {
        const url = String(input);
        if (url.endsWith('/api/auth/me')) {
          return createJsonResponse(GUARDIAN_USER);
        }
        if (url.endsWith('/api/me/profiles')) {
          return createJsonResponse(profiles);
        }
        return createJsonResponse({ errorCode: 'UNKNOWN_ERROR', message: 'Unexpected' }, 404);
      }
    );

    const { getByTestId, getByText } = renderPortal(fetchMock, 'health');

    await waitFor(() => {
      expect(getByTestId('button-download-pdf')).toBeTruthy();
    });

    fireEvent.press(getByTestId('button-download-pdf'));

    await waitFor(() => {
      expect(FileSystem.downloadAsync).toHaveBeenCalledWith(
        'http://localhost:5000/api/students/student-1/enrollment-pdf',
        'file:///cache/ficha-lucas-silva.pdf',
        {
          headers: {
            Accept: 'application/pdf',
            Authorization: 'Bearer jwt-member-token',
          },
        }
      );
      expect(Sharing.shareAsync).toHaveBeenCalledWith('file:///cache/ficha-lucas-silva.pdf', {
        mimeType: 'application/pdf',
        UTI: 'com.adobe.pdf',
        dialogTitle: 'ficha-lucas-silva.pdf',
      });
      expect(getByText('Ficha oficial baixada com sucesso!')).toBeTruthy();
    });
  });

  it('uploads medical certificate and invalidates meProfiles query', async () => {
    const profiles = createFixtureProfiles();
    let profilesFetchCount = 0;
    let uploadedPayload: unknown = null;

    const fetchMock = jest.fn<ReturnType<typeof fetch>, Parameters<typeof fetch>>(
      async (input, init) => {
        const url = String(input);
        if (url.endsWith('/api/auth/me')) {
          return createJsonResponse(GUARDIAN_USER);
        }
        if (url.endsWith('/api/me/profiles')) {
          profilesFetchCount += 1;
          const updated = profiles.map((p) =>
            p.id === 'student-1' && profilesFetchCount > 1
              ? { ...p, medicalCertificateStatus: 'PendingReview' as const }
              : p
          );
          return createJsonResponse(updated);
        }
        if (url.endsWith('/api/students/student-1/medical-certificate') && init?.method === 'POST') {
          uploadedPayload = JSON.parse(String(init.body));
          return createJsonResponse(undefined, 204);
        }
        return createJsonResponse({ errorCode: 'UNKNOWN_ERROR', message: 'Unexpected' }, 404);
      }
    );

    (DocumentPicker.getDocumentAsync as jest.Mock).mockResolvedValueOnce({
      canceled: false,
      assets: [
        {
          uri: 'file:///cache/atestado.pdf',
          name: 'atestado.pdf',
          mimeType: 'application/pdf',
          size: 120_000,
        },
      ],
    });
    (FileSystem.readAsStringAsync as jest.Mock).mockResolvedValueOnce('JVBERi0xLjQ=');

    const { getByTestId, getByText } = renderPortal(fetchMock, 'health');

    await waitFor(() => {
      expect(getByTestId('button-upload-certificate')).toBeTruthy();
    });

    fireEvent.press(getByTestId('button-upload-certificate'));

    await waitFor(() => {
      expect(uploadedPayload).toEqual({
        fileBase64: 'JVBERi0xLjQ=',
        contentType: 'application/pdf',
      });
      expect(profilesFetchCount).toBeGreaterThanOrEqual(2);
      expect(
        getByText('Atestado médico enviado com sucesso! Aguarde a análise da academia.')
      ).toBeTruthy();
    });
  });

  it('rejects disallowed certificate mime type before upload', async () => {
    const profiles = createFixtureProfiles();
    let uploadCalled = false;

    const fetchMock = jest.fn<ReturnType<typeof fetch>, Parameters<typeof fetch>>(
      async (input, init) => {
        const url = String(input);
        if (url.endsWith('/api/auth/me')) {
          return createJsonResponse(GUARDIAN_USER);
        }
        if (url.endsWith('/api/me/profiles')) {
          return createJsonResponse(profiles);
        }
        if (url.includes('/medical-certificate') && init?.method === 'POST') {
          uploadCalled = true;
          return createJsonResponse(undefined, 204);
        }
        return createJsonResponse({ errorCode: 'UNKNOWN_ERROR', message: 'Unexpected' }, 404);
      }
    );

    (DocumentPicker.getDocumentAsync as jest.Mock).mockResolvedValueOnce({
      canceled: false,
      assets: [
        {
          uri: 'file:///cache/malware.exe',
          name: 'malware.exe',
          mimeType: 'application/x-msdownload',
          size: 2048,
        },
      ],
    });

    const { getByTestId, getByText } = renderPortal(fetchMock, 'health');

    await waitFor(() => {
      expect(getByTestId('button-upload-certificate')).toBeTruthy();
    });

    fireEvent.press(getByTestId('button-upload-certificate'));

    await waitFor(() => {
      expect(
        getByText('Formato não permitido. Envie PDF, PNG, JPEG ou WEBP.')
      ).toBeTruthy();
    });

    expect(uploadCalled).toBe(false);
    expect(FileSystem.readAsStringAsync).not.toHaveBeenCalled();
  });
});
