import { useEffect, useState } from 'react';
import { catalogApi } from '../api/services';
import { useAuth } from '../context/AuthContext';
import type { TrendingCatalogDto, TrendingEntryDto } from '../types/api';

const CACHE_TTL_MS = 25_000;

let cachedSnapshot: TrendingCatalogDto | null = null;
let cachedAtMs = 0;
let inflightPromise: Promise<TrendingCatalogDto | null> | null = null;

async function fetchTrendingDeduplicated(): Promise<TrendingCatalogDto | null> {
  const now = Date.now();
  if (cachedSnapshot && now - cachedAtMs < CACHE_TTL_MS) {
    return cachedSnapshot;
  }

  if (inflightPromise) {
    return inflightPromise;
  }

  inflightPromise = catalogApi
    .getTrending(8)
    .then((res) => {
      cachedSnapshot = res;
      cachedAtMs = Date.now();
      return res;
    })
    .catch(() => cachedSnapshot)
    .finally(() => {
      inflightPromise = null;
    });

  return inflightPromise;
}

export function resetTrendingClientCacheForTests(): void {
  cachedSnapshot = null;
  cachedAtMs = 0;
  inflightPromise = null;
}

export function useTrendingEntry(
  scope: 'offers' | 'hotels',
  entityId: string | undefined
): TrendingEntryDto | null {
  const { apiOnline } = useAuth();
  const [snapshot, setSnapshot] = useState<TrendingCatalogDto | null>(() => cachedSnapshot);

  useEffect(() => {
    if (apiOnline !== true || !entityId) {
      return;
    }

    let active = true;
    fetchTrendingDeduplicated().then((data) => {
      if (active && data) {
        setSnapshot(data);
      }
    });
    return () => {
      active = false;
    };
  }, [apiOnline, entityId]);

  if (!entityId || !snapshot) return null;
  const list = scope === 'offers' ? snapshot.offers : snapshot.hotels;
  const normalized = entityId.toLowerCase();
  return list.find((item) => item.id.toLowerCase() === normalized) ?? null;
}
