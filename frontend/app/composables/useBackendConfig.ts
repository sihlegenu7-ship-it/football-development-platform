export function useBackendConfig() {
  const runtimeConfig = useRuntimeConfig();
  const apiBaseUrl = (runtimeConfig.public.apiBaseUrl ?? 'http://localhost:5135').replace(/\/$/, '');

  return {
    apiBaseUrl,
  };
}
