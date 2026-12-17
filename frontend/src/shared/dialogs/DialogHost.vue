<script setup lang="ts">
import { computed } from 'vue';
import { useI18n } from 'vue-i18n';
import Dialog from 'primevue/dialog';
import { dialogComponent, useDialogs } from './dialogs';

const { t } = useI18n();
const dialogs = useDialogs();
const visible = computed({
  get: () => dialogs.top !== null,
  set: (v: boolean) => {
    if (!v) dialogs.closeAll();
  },
});
const component = computed(() => (dialogs.top ? dialogComponent(dialogs.top.kind) : undefined));
</script>

<template>
  <Dialog
    v-model:visible="visible"
    modal
    dismissable-mask
    :close-on-escape="true"
    :draggable="false"
    class="mdms-dialog"
    :style="{ width: 'min(1100px, 96vw)' }"
    :pt="{ header: { class: 'mdms-dialog-head' } }"
  >
    <template #header>
      <div class="row" style="gap: 10px; align-items: center">
        <button v-if="dialogs.canGoBack" type="button" class="btn sm" data-testid="dialog-back" @click="dialogs.back()">
          ← {{ t('common.back') }}
        </button>
        <h2 class="mdms-dialog-title">{{ dialogs.top?.title ?? dialogs.top?.key }}</h2>
      </div>
    </template>
    <component :is="component" v-if="component && dialogs.top" :key="`${dialogs.top.kind}:${dialogs.top.key}:${dialogs.stack.length}`" :entry-key="dialogs.top.key" />
  </Dialog>
</template>
