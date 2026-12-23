import { Badge, createTheme, Loader, Pagination } from '@mantine/core';

export const theme = createTheme({
  primaryColor: 'teal',
  // Shade 9 keeps white button text above the 4.5:1 contrast minimum.
  primaryShade: 9,
  defaultRadius: 'md',
  fontFamily: 'Inter, system-ui, -apple-system, "Segoe UI", sans-serif',
  components: {
    // Tinted badges with dark text stay readable in every status colour; solid yellow with white would not.
    Badge: Badge.extend({ defaultProps: { variant: 'light' } }),
    // Loaders carry an aria-label, which needs a role to be announced.
    Loader: Loader.extend({ defaultProps: { role: 'status' } }),
    // The arrow buttons show only an icon, so they need names.
    Pagination: Pagination.extend({
      defaultProps: { getControlProps: (control) => ({ 'aria-label': `${control} page` }) },
    }),
  },
});

// Text on tinted and white backgrounds. Mantine's own shades fall short of 4.5:1.
const TEXT = {
  teal: '#066649',
  yellow: '#8a4b00',
  blue: '#1556a0',
  violet: '#5f3dc4',
  indigo: '#364fc7',
  gray: '#343a40',
  red: '#a51111',
};

export const cssVariablesResolver = () => ({
  variables: {},
  dark: {},
  light: {
    '--mantine-color-dimmed': '#565e66',
    '--mantine-color-error': '#c92a2a',
    ...Object.fromEntries(Object.entries(TEXT).map(([name, hex]) => [`--mantine-color-${name}-light-color`, hex])),
  },
});
