FROM mcr.microsoft.com/playwright:v1.58.2-noble

WORKDIR /workspace

# Keep entrypoint simple so compose can pass SPEC via env.
ENTRYPOINT ["bash", "-lc"]
CMD ["./scripts/e2e/run-suite.sh \"${SPEC:-}\""]
