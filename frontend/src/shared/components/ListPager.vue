<script setup lang="ts">
import { useI18n } from 'vue-i18n';
import { formatNumber } from '@/shared/formatting/format';

defineProps<{ page: number; pages: number; total: number; loading?: boolean }>();
defineEmits<{ go: [page: number] }>();
const { t, locale } = useI18n();
</script>

<template>
  <div class="row pager" style="gap: 8px; align-items: center; justify-content: flex-end; margin-top: 8px" data-testid="pager">
    <span class="sm mut">{{ t('list.total', { n: formatNumber(total, locale) }) }}</span>
    <button type="button" class="btn sm" :disabled="page <= 1 || loading" :aria-label="t('list.previous')" @click="$emit('go', page - 1)">‹</button>
    <span class="sm">{{ t('list.page', { page, pages }) }}</span>
    <button type="button" class="btn sm" :disabled="page >= pages || loading" :aria-label="t('list.next')" @click="$emit('go', page + 1)">›</button>
  </div>
</template>
