import { Alert, Button, Center, Loader, Text } from '@mantine/core';
import { errorMessage } from '../api/client';

/** Loading, error and empty states for a list query; renders the children otherwise. */
export function ListState({ query, empty, children }) {
  if (query.isPending) {
    return (
      <Center p="xl">
        <Loader aria-label="Loading" />
      </Center>
    );
  }
  if (query.isError) {
    return (
      <Alert color="red">
        {errorMessage(query.error)}{' '}
        <Button variant="subtle" size="xs" onClick={() => query.refetch()}>
          Try again
        </Button>
      </Alert>
    );
  }
  if (query.data.items.length === 0) return <Text c="dimmed">{empty}</Text>;
  return children;
}
