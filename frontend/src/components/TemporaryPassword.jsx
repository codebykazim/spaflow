import { Button, Code, CopyButton, Group, Modal, Stack, Text } from '@mantine/core';

/** Shown once: the API keeps only a hash, so it cannot be read again. */
export function TemporaryPassword({ account, onClose }) {
  return (
    <Modal opened={!!account} onClose={onClose} title="Temporary password" closeOnClickOutside={false}>
      {account && (
        <Stack>
          <Text size="sm">
            Give this to {account.email}. It will not be shown again, and it must be changed at first sign-in.
          </Text>
          <Group>
            <Code fz="md">{account.password}</Code>
            <CopyButton value={account.password}>
              {({ copied, copy }) => (
                <Button size="xs" variant="default" onClick={copy}>
                  {copied ? 'Copied' : 'Copy'}
                </Button>
              )}
            </CopyButton>
          </Group>
        </Stack>
      )}
    </Modal>
  );
}
