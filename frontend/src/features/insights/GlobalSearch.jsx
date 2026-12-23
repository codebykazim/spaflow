import { Anchor, Popover, Stack, Text, TextInput } from '@mantine/core';
import { useDebouncedValue } from '@mantine/hooks';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { Link } from 'react-router';
import * as api from './api';

const byName = (path) => (hit) => `${path}?search=${encodeURIComponent(hit.label.split(' · ')[0])}`;

const GROUPS = [
  ['guests', 'Guests', byName('/guests')],
  ['therapists', 'Therapists', (hit) => `/therapists/${hit.id}`],
  ['services', 'Services', byName('/services')],
  ['sales', 'Sales', byName('/sales')],
];

export function GlobalSearch() {
  const [text, setText] = useState('');
  const [open, setOpen] = useState(false);
  const [term] = useDebouncedValue(text.trim(), 250);
  const { data } = useQuery({ queryKey: ['search', term], queryFn: () => api.search(term), enabled: term.length >= 2 });
  const found = data && GROUPS.filter(([key]) => data[key].length > 0);

  return (
    <Popover opened={open && term.length >= 2 && !!data} onChange={setOpen} width={300} position="bottom-start" withRoles={false}>
      <Popover.Target>
        <TextInput
          aria-label="Search everything"
          placeholder="Search"
          value={text}
          onFocus={() => setOpen(true)}
          onChange={(e) => {
            setText(e.currentTarget.value);
            setOpen(true);
          }}
        />
      </Popover.Target>
      <Popover.Dropdown>
        <Stack gap={4}>
          {found?.length === 0 && <Text size="sm">No matches.</Text>}
          {found?.map(([key, title, linkTo]) => (
            <Stack key={key} gap={2}>
              <Text size="xs" c="dimmed">
                {title}
              </Text>
              {data[key].map((hit) => (
                <Anchor key={hit.id} size="sm" component={Link} to={linkTo(hit)} onClick={() => setOpen(false)}>
                  {hit.label}
                </Anchor>
              ))}
            </Stack>
          ))}
        </Stack>
      </Popover.Dropdown>
    </Popover>
  );
}
