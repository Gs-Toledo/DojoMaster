import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { queryKeys } from '@dojomaster/shared/queryKeys';
import type {
  MemberProfileDto,
  UploadMedicalCertificateRequest,
} from '@dojomaster/shared/types';
import { useAuth } from '@/providers/AuthContext';

export interface UploadMedicalCertificateVariables {
  studentId: string;
  payload: UploadMedicalCertificateRequest;
}

export function useMemberProfilesQuery() {
  const { apiClient } = useAuth();

  return useQuery<MemberProfileDto[]>({
    queryKey: queryKeys.meProfiles,
    queryFn: () => apiClient.get<MemberProfileDto[]>('/api/me/profiles'),
  });
}

export function useUploadMedicalCertificateMutation() {
  const { apiClient } = useAuth();
  const queryClient = useQueryClient();

  return useMutation<void, Error, UploadMedicalCertificateVariables>({
    mutationFn: ({ studentId, payload }) =>
      apiClient.post<void>(
        `/api/students/${encodeURIComponent(studentId)}/medical-certificate`,
        payload
      ),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: queryKeys.meProfiles });
    },
  });
}
