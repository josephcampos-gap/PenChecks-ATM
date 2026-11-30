<script setup lang="ts">
import { ref } from 'vue'
import Button from 'primevue/button'
import Card from 'primevue/card'
import InputNumber from 'primevue/inputnumber'
import Message from 'primevue/message'
import Select from 'primevue/select'
import { transfer, type Account } from '../api'

const props = defineProps<{ accounts: Account[] }>()
const emit = defineEmits<{ done: [] }>()

const fromAccountId = ref(props.accounts[0]?.id ?? 1)
const toAccountId = ref(props.accounts[1]?.id ?? 2)
const amount = ref<number | null>(null)
const error = ref('')
const busy = ref(false)

async function submit() {
  error.value = ''
  busy.value = true
  try {
    await transfer(fromAccountId.value, toAccountId.value, amount.value ?? 0)
    amount.value = null
    emit('done')
  } catch (e) {
    error.value = (e as Error).message
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <Card>
    <template #title>Transfer</template>
    <template #content>
      <form class="form" @submit.prevent="submit">
        <Select v-model="fromAccountId" :options="accounts" option-label="name" option-value="id" aria-label="From account" fluid>
          <template #value="{ value }">From {{ accounts.find((a) => a.id === value)?.name }}</template>
        </Select>
        <Select v-model="toAccountId" :options="accounts" option-label="name" option-value="id" aria-label="To account" fluid>
          <template #value="{ value }">To {{ accounts.find((a) => a.id === value)?.name }}</template>
        </Select>
        <InputNumber v-model="amount" mode="currency" currency="USD" locale="en-US" :min="0.01" :max="10000"
          placeholder="Amount" aria-label="Amount" fluid />
        <Button type="submit" label="Transfer" :loading="busy" />
        <Message v-if="error" severity="error">{{ error }}</Message>
      </form>
    </template>
  </Card>
</template>
