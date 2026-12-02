#!/usr/bin/env bash
set -euo pipefail

if [[ -z "${KAFKA_BOOTSTRAP_SERVERS:-}" ]]; then
  echo "Erro: KAFKA_BOOTSTRAP_SERVERS não foi definida." >&2
  exit 1
fi
if [[ -z "${KAFKA_PARTICOES_POR_TOPICO:-}" ]]; then
  echo "Erro: KAFKA_PARTICOES_POR_TOPICO não foi definida." >&2
  exit 1
fi
if [[ -z "${TOPICO_PROPOSTAS_RECEBIDAS:-}" ]]; then
  echo "Erro: TOPICO_PROPOSTAS_RECEBIDAS não foi definida." >&2
  exit 1
fi
if [[ -z "${TOPICO_PROPOSTAS_AVALIADAS:-}" ]]; then
  echo "Erro: TOPICO_PROPOSTAS_AVALIADAS não foi definida." >&2
  exit 1
fi

for topico in "$TOPICO_PROPOSTAS_RECEBIDAS" "$TOPICO_PROPOSTAS_AVALIADAS"; do
  /opt/kafka/bin/kafka-topics.sh \
    --bootstrap-server "$KAFKA_BOOTSTRAP_SERVERS" \
    --create \
    --if-not-exists \
    --topic "$topico" \
    --partitions "$KAFKA_PARTICOES_POR_TOPICO" \
    --replication-factor 1
done

/opt/kafka/bin/kafka-topics.sh --bootstrap-server "$KAFKA_BOOTSTRAP_SERVERS" \
  --describe --topic "$TOPICO_PROPOSTAS_RECEBIDAS"
/opt/kafka/bin/kafka-topics.sh --bootstrap-server "$KAFKA_BOOTSTRAP_SERVERS" \
  --describe --topic "$TOPICO_PROPOSTAS_AVALIADAS"
